// 真实压感 / 笔身语义读取（Windows 层，方案 §6.1）。
//
// 数据来源与优先级：
//   1. GetPointerInfo / GetPointerPenInfo（WM_POINTER 原生）：压感 0–1024、penFlags 含
//      INVERTED（笔身反转）与 ERASER（橡皮笔尖）、接触面积 —— 这是「笔尾当橡皮」的唯一来源；
//   2. 上层（UI）可直接用 Avalonia 的指针属性（PointerUpdateKind / Pressure）作为压感主路径；
//   3. 鼠标 / 触控没有压感 → 给常量。
//
// 安全护栏：结构体布局若与目标机不一致，pointerType / dwPressure 会是离谱值 ——
// 此时一律判定为「不可用」并回落到常量，绝不把垃圾值当成「笔身反转」去擦用户笔迹。
using System.Runtime.InteropServices;

namespace SmartSideBAR.Windows.Ink;

/// <summary>一次原始指针采样（已归一化）。</summary>
public readonly record struct StylusPointerSample(
    bool IsPen,
    bool IsTouch,
    bool IsInverted,
    bool IsEraserTip,
    /// <summary>压感 0~1。</summary>
    double Pressure,
    /// <summary>接触面积 0~1（触控手掌接近 1，笔接近 0）。</summary>
    double ContactArea,
    double TiltX,
    double TiltY);

public sealed class StylusPressureReader
{
    /// <summary>WM_POINTER 的原始压感上限。</summary>
    public const int MaxRawPressure = 1024;

    private const uint PointerTypePen = 2;
    private const uint PointerTypeTouch = 4;
    private const uint PenFlagInverted = 0x00000002;
    private const uint PenFlagEraser = 0x00000004;

    /// <summary>原始压感（0–1024）→ 0~1。越界一律夹到 [0,1]。</summary>
    public static double NormalizePressure(int raw)
        => Math.Clamp(raw / (double)MaxRawPressure, 0, 1);

    /// <summary>原始接触面积 → 0~1（上限取自设备的 contactAreaMax）。</summary>
    public static double NormalizeContactArea(uint raw, uint max)
        => max == 0 ? 0 : Math.Clamp(raw / (double)max, 0, 1);

    /// <summary>笔身反转（笔尾朝下）。</summary>
    public static bool IsInverted(uint penFlags) => (penFlags & PenFlagInverted) != 0;

    /// <summary>硬件报告的橡皮笔尖。</summary>
    public static bool IsEraserTip(uint penFlags) => (penFlags & PenFlagEraser) != 0;

    /// <summary>
    /// 读取当前指针的原生信息。失败或数据不可信时返回 null（调用方回落常量）。
    /// </summary>
    public static StylusPointerSample? Read(nint hwnd)
    {
        if (hwnd == 0) return null;
        try
        {
            if (!GetPointerInfo(hwnd, out var info)) return null;
            var type = info.pointerType;
            var isPen = type == PointerTypePen;
            var isTouch = type == PointerTypeTouch;
            if (!isPen && !isTouch) return null;

            // 布局不可信的护栏: 压感必须落在合法区间, 否则整份数据作废
            if (info.dwRawPressure > MaxRawPressure) return null;

            var pressure = NormalizePressure((int)info.dwRawPressure);
            var contact = NormalizeContactArea(info.contactArea, info.contactAreaMax);
            var inverted = false;
            var eraser = false;
            if (isPen && GetPointerPenInfo(info.pointerId, out var pen))
            {
                inverted = IsInverted(pen.penFlags);
                eraser = IsEraserTip(pen.penFlags);
            }

            return new StylusPointerSample(isPen, isTouch, inverted, eraser, pressure, contact, 0, 0);
        }
        catch (Exception)
        {
            return null;
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetPointerInfo(nint hwnd, out POINTER_INFO pointerInfo);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetPointerPenInfo(uint pointerId, out POINTER_PEN_INFO penInfo);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINTER_INFO
    {
        public uint pointerType;
        public uint pointerId;
        public uint frameId;
        public uint pointerFlags;
        public nint sourceDevice;
        public nint hwndTarget;
        public POINT ptPixelLocation;
        public POINT ptHimetricLocation;
        public POINT ptPixelLocationRaw;
        public POINT ptHimetricLocationRaw;
        public uint dwTime;
        public uint historyCount;
        public int InputData;
        public uint dwKeyStates;
        public ulong PerformanceCount;
        public uint ButtonChangeType;
        public uint dwRawPressure;
        public uint contactArea;
        public uint contactAreaMax;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINTER_PEN_INFO
    {
        public POINTER_INFO pointerInfo;
        public uint dwFlags;
        public uint dwPressure;
        public uint penFlags;
        public uint nCoarsePressure;
        public POINT ptContact;
        public uint contactArea;
        public uint contactAreaMax;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }
}
