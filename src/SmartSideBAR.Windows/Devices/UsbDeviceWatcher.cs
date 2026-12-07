// §6.6: 直接读取系统事件。
// 三层检测 (对齐 v1.1 usb.ts):
//   1. WMI Win32_VolumeChangeEvent 事件驱动 (ManagementEventWatcher)
//   2. WM_DEVICECHANGE 广播 (所有顶层窗口) → 差异扫描
//   3. WMI CIM 综合扫描 (USB 物理磁盘 → 分区 → 逻辑磁盘, 覆盖 USB 3.0 SATA 桥接)
// 声音提醒: 双音 SystemSounds.Asterisk (v1.1 playUsbSound)
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using SmartSideBAR.Core.Configuration;
using SmartSideBAR.Core.Messaging;
using SmartSideBAR.Windows.Native;

namespace SmartSideBAR.Windows.Devices;

public sealed record UsbDriveInfo(string Drive, string? Label, double SizeGb, bool Removable);

public sealed record UsbArrived(UsbDriveInfo Info);
public sealed record UsbRemoved(UsbDriveInfo Info);

public interface IUsbWatcher
{
    void Start(nint hostHwnd);
    void Stop();
    IReadOnlyList<UsbDriveInfo> ListRemovable();
}

public sealed class UsbDeviceWatcher(
    IWndProcHook hook,
    IEventBus bus,
    ConfigService config,
    ILogger<UsbDeviceWatcher>? log = null) : IUsbWatcher, IDisposable
{
    private const uint WM_DEVICECHANGE = 0x0219;
    private const uint DBT_DEVICEARRIVAL = 0x8000;
    private const uint DBT_DEVICEREMOVECOMPLETE = 0x8004;
    private const uint DBT_DEVNODES_CHANGED = 0x0007;
    private const uint DBT_DEVTYP_VOLUME = 0x00000002;

    /// <summary>DEV_BROADCAST_VOLUME 头（D1: 从 lParam 直接解盘符，零 WMI）。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct DevBroadcastVolume
    {
        public uint Size;
        public uint DeviceType;
        public uint Reserved;
        public uint UnitMask;
        public ushort Flags;
    }

    private readonly object _gate = new();
    private nint _hwnd;
    private WndProcCallback? _callback;
    private Dictionary<string, UsbDriveInfo> _lastDrives = [];
    private ManagementEventWatcher? _wmiWatcher;
    private bool _running;
    private int _rescanInFlight;

    public void Start(nint hostHwnd)
    {
        if (_hwnd != 0) return;
        _hwnd = hostHwnd;
        _running = true;
        _lastDrives = Snapshot();
        _callback = OnDeviceChange;
        if (!hook.Add(hostHwnd, _callback))
        {
            log?.LogWarning("[USB] 消息钩子安装失败, U 盘插拔提醒不可用");
        }
        StartWmiWatcher();
        log?.LogInformation("[USB] 已监听 WM_DEVICECHANGE + WMI VolumeChangeEvent (基线 {Count} 个可移动盘)", _lastDrives.Count);
    }

    public void Stop()
    {
        _running = false;
        if (_callback is not null) hook.Remove(_hwnd, _callback);
        _hwnd = 0;
        StopWmiWatcher();
        log?.LogInformation("[USB] 已停止监听");
    }

    public IReadOnlyList<UsbDriveInfo> ListRemovable() =>
        Snapshot().Values.ToArray();

    // ---- WMI 事件监听 (v1.1 主路径: Win32_VolumeChangeEvent) ----

    private void StartWmiWatcher()
    {
        try
        {
            var query = new WqlEventQuery("SELECT * FROM Win32_VolumeChangeEvent");
            _wmiWatcher = new ManagementEventWatcher(query);
            _wmiWatcher.EventArrived += (_, args) =>
            {
                if (!_running) return;
                var driveName = args.NewEvent["DriveName"]?.ToString() ?? "unknown";
                var eventType = args.NewEvent["EventType"]?.ToString() ?? "0";
                log?.LogInformation("[USB] WMI 事件: type={Type}, drive={Drive}", eventType, driveName);
                // EventType: 2 = arrival, 3 = removal
                var delay = eventType == "2" ? 300 : 500;
                _ = Task.Run(async () =>
                {
                    await Task.Delay(delay).ConfigureAwait(false);
                    if (!_running) return;
                    RescanWithDiff();
                });
            };
            _wmiWatcher.Start();
            log?.LogInformation("[USB] WMI VolumeChangeEvent 监听已启动");
        }
        catch (Exception ex)
        {
            log?.LogWarning(ex, "[USB] WMI 事件监听启动失败, 依赖 WM_DEVICECHANGE 广播");
        }
    }

    private void StopWmiWatcher()
    {
        if (_wmiWatcher is null) return;
        try
        {
            _wmiWatcher.Stop();
            _wmiWatcher.Dispose();
        }
        catch { /* 尽力而为 */ }
        _wmiWatcher = null;
    }

    private nint OnDeviceChange(nint hwnd, uint msg, nuint wParam, nint lParam, ref bool handled)
    {
        if (msg != WM_DEVICECHANGE) return 0;
        handled = true;

        // D1 快路径: 卷到达/移除直接读 dbcv_unitmask，<100ms 发事件；
        // WMI 仍保留在 900ms 后的补扫里做 label/容量 enrichment。
        var eventType = (uint)wParam;
        if (eventType is DBT_DEVICEARRIVAL or DBT_DEVICEREMOVECOMPLETE &&
            TryHandleVolumeChange(eventType, lParam))
        {
            ScheduleRescan();
            return 0;
        }

        // 设备节点变化等非卷事件: 同步 WMI 枚举(磁盘→分区→逻辑盘)会把 UI 线程卡住数百毫秒,
        // 统一交给后台合并重扫; 卷到达/移除已由上面的快路径即时广播。
        ScheduleRescan();
        return 0;
    }

    /// <summary>卷挂载后文件系统可能未就绪：延迟一次补扫（同时做 WMI enrichment）。
    /// 插拔风暴会连发多条设备消息, 用单飞标志合并成一次重扫。</summary>
    private void ScheduleRescan()
    {
        if (Interlocked.Exchange(ref _rescanInFlight, 1) == 1) return;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(900).ConfigureAwait(false);
                if (_running) RescanWithDiff();
            }
            catch { /* 尽力而为 */ }
            finally { Interlocked.Exchange(ref _rescanInFlight, 0); }
        });
    }

    /// <summary>
    /// D1: 从 WM_DEVICECHANGE 的 lParam 直接解析盘符并立即广播。
    /// 返回 true 表示已走快路径（无需再等 WMI 差异扫描）。
    /// </summary>
    private bool TryHandleVolumeChange(uint eventType, nint lParam)
    {
        if (!config.Current.Usb.Enabled) return false;
        if (!TryReadVolumeMask(lParam, out var mask)) return false;
        var drives = DriveLettersFromMask(mask);
        if (drives.Count == 0) return false;

        if (eventType == DBT_DEVICEARRIVAL)
        {
            var arrived = new List<UsbDriveInfo>();
            lock (_gate)
            {
                foreach (var drive in drives)
                {
                    if (_lastDrives.ContainsKey(drive)) continue;
                    var info = InfoFor(drive);
                    _lastDrives[drive] = info;
                    arrived.Add(info);
                }
            }
            foreach (var info in arrived)
            {
                bus.Publish(new UsbArrived(info));
                PlayUsbSound();
                log?.LogInformation("[USB] 接入(快路径) {Drive} ({Label}, {Gb}GB)", info.Drive, info.Label, info.SizeGb);
            }
            return true;
        }

        var removed = new List<UsbDriveInfo>();
        lock (_gate)
        {
            foreach (var drive in drives)
            {
                if (_lastDrives.Remove(drive, out var info)) removed.Add(info);
            }
        }
        foreach (var info in removed)
        {
            bus.Publish(new UsbRemoved(info));
            log?.LogInformation("[USB] 移除(快路径) {Drive}", info.Drive);
        }
        return true;
    }

    private static bool TryReadVolumeMask(nint lParam, out uint mask)
    {
        mask = 0;
        if (lParam == 0) return false;
        try
        {
            var vol = Marshal.PtrToStructure<DevBroadcastVolume>(lParam);
            if (vol.Size < 12 || vol.DeviceType != DBT_DEVTYP_VOLUME) return false;
            mask = vol.UnitMask;
            return mask != 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>单元位掩码 → 盘符列表（"E:\\" 形式）。</summary>
    internal static IReadOnlyList<string> DriveLettersFromMask(uint mask)
    {
        var list = new List<string>();
        for (var i = 0; i < 26; i++)
        {
            if ((mask & (1u << i)) == 0) continue;
            list.Add($"{(char)('A' + i)}:\\");
        }
        return list;
    }

    /// <summary>快路径只读 DriveInfo（廉价），不做 WMI。</summary>
    private static UsbDriveInfo InfoFor(string drive)
    {
        try
        {
            var d = new DriveInfo(drive);
            if (!d.IsReady) return new UsbDriveInfo(drive, null, 0, true);
            var gb = Math.Round(d.TotalSize / 1073741824.0, 1);
            var label = string.IsNullOrWhiteSpace(d.VolumeLabel) ? null : d.VolumeLabel;
            return new UsbDriveInfo(drive, label, gb, d.DriveType == DriveType.Removable);
        }
        catch
        {
            return new UsbDriveInfo(drive, null, 0, true);
        }
    }

    private void RescanWithDiff()
    {
        // 监控被关掉后快照清空, 差分会把仍在位的 U 盘全部误报"已移除"
        if (!config.Current.Usb.Enabled) return;
        List<UsbDriveInfo> added;
        List<UsbDriveInfo> removed;
        lock (_gate)
        {
            var now = Snapshot();
            (added, removed) = DiffDrives(_lastDrives, now);
            _lastDrives = now;
        }
        foreach (var info in added)
        {
            bus.Publish(new UsbArrived(info));
            PlayUsbSound();
            log?.LogInformation("[USB] 接入 {Drive} ({Label}, {Gb}GB)", info.Drive, info.Label, info.SizeGb);
        }
        foreach (var info in removed)
        {
            bus.Publish(new UsbRemoved(info));
            log?.LogInformation("[USB] 移除 {Drive}", info.Drive);
        }
    }

    // ---- v1.1 双音提示音 (SystemAsterisk x2, winmm 直调) ----

    private static void PlayUsbSound()
    {
        _ = Task.Run(() =>
        {
            try
            {
                Winmm.PlaySound("SystemAsterisk", 0, Winmm.SND_ALIAS | Winmm.SND_ASYNC);
                Thread.Sleep(240);
                Winmm.PlaySound("SystemAsterisk", 0, Winmm.SND_ALIAS | Winmm.SND_ASYNC);
            }
            catch { /* 尽力而为 */ }
        });
    }

    /// <summary>驱动器快照差异 (纯函数, 单测锁定)。</summary>
    internal static (List<UsbDriveInfo> Added, List<UsbDriveInfo> Removed) DiffDrives(
        Dictionary<string, UsbDriveInfo> before, Dictionary<string, UsbDriveInfo> after)
    {
        var added = after.Values.Where(d => !before.ContainsKey(d.Drive)).ToList();
        var removed = before.Values.Where(d => !after.ContainsKey(d.Drive)).ToList();
        return (added, removed);
    }

    /// <summary>综合快照: 优先 WMI CIM 关联查询, 失败回退 DriveInfo。</summary>
    private Dictionary<string, UsbDriveInfo> Snapshot()
    {
        if (!config.Current.Usb.Enabled) return [];

        // 第 1 层: WMI CIM 综合扫描 (覆盖 USB 3.0 SATA 桥接移动硬盘)
        var wmiResult = SnapshotWmi();
        if (wmiResult.Count > 0) return wmiResult;

        // 第 2 层: 回退 DriveInfo (WMI 不可用时)
        return SnapshotDriveInfo();
    }

    /// <summary>WMI CIM 关联查询: USB 物理磁盘 → 分区 → 逻辑磁盘。</summary>
    private Dictionary<string, UsbDriveInfo> SnapshotWmi()
    {
        var result = new Dictionary<string, UsbDriveInfo>(StringComparer.OrdinalIgnoreCase);
        try
        {
            // Part A: DriveType=2(Removable) or 5(CDRom) 直接检测
            using var diskSearcher = new ManagementObjectSearcher(
                "SELECT DeviceID, VolumeName, DriveType, Size FROM Win32_LogicalDisk WHERE DriveType=2 OR DriveType=5");
            using var diskResults = diskSearcher.Get();
            foreach (var obj in diskResults.Cast<ManagementObject>())
            {
                using (obj)
                {
                    var drive = obj["DeviceID"]?.ToString();
                    if (string.IsNullOrEmpty(drive)) continue;
                    var label = obj["VolumeName"]?.ToString();
                    var size = obj["Size"] != null ? Convert.ToDouble(obj["Size"]) : 0.0;
                    var gb = size > 0 ? Math.Round(size / 1073741824.0, 1) : 0.0;
                    result[drive] = new UsbDriveInfo(drive,
                        string.IsNullOrWhiteSpace(label) ? null : label, gb, true);
                }
            }

            // Part B: USB 物理磁盘 CIM 关联 (覆盖 USB 3.0 SATA 桥接芯片, DriveType=Fixed 的移动硬盘)
            using var usbSearcher = new ManagementObjectSearcher(
                "SELECT * FROM Win32_DiskDrive WHERE InterfaceType='USB' OR PNPDeviceID LIKE '%USB%' OR PNPDeviceID LIKE '%USBSTOR%' OR MediaType='Removable media' OR MediaType='External hard disk media'");
            using var usbResults = usbSearcher.Get();
            foreach (var disk in usbResults.Cast<ManagementObject>())
            {
                using (disk)
                {
                    // CIM 关联: DiskDrive → DiskPartition → LogicalDisk
                    foreach (var partition in disk.GetRelated("Win32_DiskDriveToDiskPartition").Cast<ManagementObject>())
                    {
                        using (partition)
                        {
                            foreach (var ld in partition.GetRelated("Win32_LogicalDiskToPartition").Cast<ManagementObject>())
                            {
                                using (ld)
                                {
                                    var did = ld["DeviceID"]?.ToString();
                                    if (string.IsNullOrEmpty(did) || result.ContainsKey(did)) continue;
                                    var label = ld["VolumeName"]?.ToString();
                                    var size = ld["Size"] != null ? Convert.ToDouble(ld["Size"]) : 0.0;
                                    var gb = size > 0 ? Math.Round(size / 1073741824.0, 1) : 0.0;
                                    result[did] = new UsbDriveInfo(did,
                                        string.IsNullOrWhiteSpace(label) ? null : label, gb, false);
                                }
                            }
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            log?.LogWarning(ex, "[USB] WMI 扫描异常, 回退 DriveInfo");
        }
        return result;
    }

    /// <summary>DriveInfo 回退扫描 (WMI 不可用时)。</summary>
    private Dictionary<string, UsbDriveInfo> SnapshotDriveInfo()
    {
        var result = new Dictionary<string, UsbDriveInfo>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var d in DriveInfo.GetDrives())
            {
                if (d.DriveType is not (DriveType.Removable or DriveType.CDRom)) continue;
                result[d.Name] = ToInfo(d);
            }
        }
        catch (Exception ex)
        {
            log?.LogWarning(ex, "[USB] DriveInfo 扫描异常");
        }
        return result;
    }

    private static UsbDriveInfo ToInfo(DriveInfo d)
    {
        double gb = 0;
        string? label = null;
        try
        {
            if (d.IsReady)
            {
                gb = Math.Round(d.TotalSize / 1073741824.0, 1);
                label = string.IsNullOrWhiteSpace(d.VolumeLabel) ? null : d.VolumeLabel;
            }
        }
        catch { /* 移除竞态: 元数据尽力而为 */ }
        return new UsbDriveInfo(d.Name, label, gb, d.DriveType == DriveType.Removable);
    }

    public void Dispose() => Stop();
}
