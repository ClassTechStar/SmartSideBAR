// §6.7: System.Management 同源 WMI, E4 状态映射修复。
// 轮询间隔消费 config.printer.pollIntervalSec; 状态变化 → bus.Publish(PrinterChanged)。
using System.Management;
using Microsoft.Extensions.Logging;
using SmartSideBAR.Core.Configuration;
using SmartSideBAR.Core.Devices;
using SmartSideBAR.Core.Messaging;

namespace SmartSideBAR.Windows.Devices;

public sealed record PrinterInfo(string Name, PrinterState State, string WireState);

public sealed record PrinterChanged(IReadOnlyList<PrinterInfo> Printers);

public interface IPrinterMonitor
{
    void Start();
    void Stop();
    IReadOnlyList<PrinterInfo> Query();
}

public sealed class PrinterMonitor(
    ConfigService config,
    IEventBus bus,
    ILogger<PrinterMonitor>? log = null) : IPrinterMonitor, IDisposable
{
    private System.Threading.Timer? _timer;
    private string _lastHash = "";
    private readonly object _gate = new();

    public void Start()
    {
        lock (_gate)
        {
            if (_timer is not null) return;
            // P2-C: 先枚举一次；无打印机时进入低频"发现"节奏，而不是 3s 常驻空转。
            _timer = new System.Threading.Timer(_ => PollOnce(), null, TimeSpan.Zero, Timeout.InfiniteTimeSpan);
            log?.LogInformation("[Printer] 已启动按需轮询");
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            _timer?.Dispose();
            _timer = null;
            log?.LogInformation("[Printer] 已停止轮询");
        }
    }

    public IReadOnlyList<PrinterInfo> Query()
    {
        var list = new List<PrinterInfo>();
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Name, PrinterStatus, DetectedErrorState FROM Win32_Printer");
            using var results = searcher.Get(); // B20: 集合不释放 = 每次轮询泄漏一个 WMI 句柄
            foreach (ManagementObject mo in results)
            {
                using (mo)
                {
                    var name = mo["Name"] as string ?? "(未知)";
                    uint? detected = mo["DetectedErrorState"] is null ? null : Convert.ToUInt32(mo["DetectedErrorState"]);
                    ushort? status = mo["PrinterStatus"] is null ? null : Convert.ToUInt16(mo["PrinterStatus"]);
                    var state = PrinterStateMapper.Map(detected, status);
                    list.Add(new PrinterInfo(name, state, PrinterStateMapper.ToWire(state)));
                }
            }
        }
        catch (Exception ex)
        {
            // WMI 服务异常 (被禁用/权限) 不阻断常驻; 下轮重试
            log?.LogWarning(ex, "[Printer] WMI 查询失败");
        }
        return list;
    }

    private void PollOnce()
    {
        try
        {
            var printers = Query();
            var hash = string.Join("|", printers.Select(p => $"{p.Name}:{p.WireState}"));
            var publish = false;
            lock (_gate)
            {
                // 首轮只建立基线: 否则每次启动都会把「当前所有异常打印机」当成变更弹一堆 Toast
                if (_lastHash.Length == 0) _lastHash = hash;
                else if (hash != _lastHash)
                {
                    _lastHash = hash;
                    publish = PrinterPollPolicy.ShouldPublish(printers.Count);
                }
                // 按打印机数量调整下一次轮询节奏（无设备 → 60s 发现一次）
                var next = PrinterPollPolicy.NextDelay(printers.Count, config.Current.Printer.PollIntervalSec);
                try { _timer?.Change(next, Timeout.InfiniteTimeSpan); }
                catch (ObjectDisposedException) { /* 正在停止 */ }
            }
            if (!publish) return;
            bus.Publish(new PrinterChanged(printers));
            log?.LogInformation("[Printer] 状态变化: {Count} 台", printers.Count);
        }
        catch (Exception ex)
        {
            log?.LogWarning(ex, "[Printer] 轮询异常");
            // 异常后也要保持轮询，避免一次 WMI 抖动就让监控永久停摆
            lock (_gate)
            {
                try { _timer?.Change(TimeSpan.FromSeconds(PrinterPollPolicy.IdleDiscoverySeconds), Timeout.InfiniteTimeSpan); }
                catch (ObjectDisposedException) { }
            }
        }
    }

    public void Dispose() => Stop();
}
