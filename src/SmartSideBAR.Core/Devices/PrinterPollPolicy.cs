// 打印机轮询策略 (P2-C)。教室无打印机是常态，常驻 3s 轮询纯属空转。
// 枚举为 0 时降到低频"发现"节奏，发现设备后回到用户配置的间隔。
namespace SmartSideBAR.Core.Devices;

public static class PrinterPollPolicy
{
    public const int IdleDiscoverySeconds = 60;
    public const int MinActiveSeconds = 3;

    /// <summary>下一次轮询间隔：无打印机时低频发现，有打印机时用配置值。</summary>
    public static TimeSpan NextDelay(int printerCount, int configuredSeconds) =>
        printerCount <= 0
            ? TimeSpan.FromSeconds(IdleDiscoverySeconds)
            : TimeSpan.FromSeconds(Math.Max(MinActiveSeconds, configuredSeconds));

    /// <summary>无打印机时不广播（也没有 UI 需要更新）。</summary>
    public static bool ShouldPublish(int printerCount) => printerCount > 0;
}
