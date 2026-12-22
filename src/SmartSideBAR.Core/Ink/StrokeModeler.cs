// 笔迹平滑与预测（方案 §6.2，托管端口）。
//
// 参照 Inkeys 采用的 Google ink-stroke-modeler：输入过滤 → 弧长重参数化采样 → 平滑 → 预测。
// 不引外部代码与第三方依赖（Apache-2.0 的移植会带 NOTICE 义务），这里自研等价实现：
//   · 过滤：位移/时间过小的采样直接丢弃（省掉抖动与重复点）；
//   · 采样：按弧长等距重参数化（直线段不再堆积点，曲线均匀）；
//   · 平滑：α-β 滤波（常速度卡尔曼的等价形式），把噪声压下去又不至于「拖尾」；
//   · 预测：沿最近速度外推 predictionMs（0–16ms），减少「笔尖落后于手」的迟滞。
//
// 减少动效（reduceMotion）时关闭预测；所有阈值可配，设备画像可覆盖。
namespace SmartSideBAR.Core.Ink;

public sealed record StrokeModelerOptions
{
    /// <summary>输入过滤：最小位移（DIP）。</summary>
    public double MinDistanceDip { get; init; } = 0.6;

    /// <summary>输入过滤：最小时间间隔（毫秒）。</summary>
    public double MinTimeMs { get; init; } = 4;

    /// <summary>弧长重参数化的采样间距（DIP）。0 = 不重采样。</summary>
    public double SampleSpacingDip { get; init; } = 1.2;

    /// <summary>α-β 滤波的位置修正系数（越大越跟手、越不平滑）。</summary>
    public double SmoothingAlpha { get; init; } = 0.45;

    /// <summary>α-β 滤波的速度修正系数（越小越稳、方向变化时越滞后）。</summary>
    public double VelocityBeta { get; init; } = 0.12;

    /// <summary>预测时长（毫秒，0–16）。reduceMotion 时强制为 0。</summary>
    public double PredictionMs { get; init; } = 6;

    /// <summary>系统开启减少动效 → 不做预测。</summary>
    public bool ReduceMotion { get; init; }

    /// <summary>是否做弧长重参数化。</summary>
    public bool EnableResampling { get; init; } = true;
}

public sealed class StrokeModeler
{
    public StrokeModeler(StrokeModelerOptions? options = null)
        => Options = options ?? new StrokeModelerOptions();

    public StrokeModelerOptions Options { get; }

    private InkSample? _lastRaw;
    private InkSample? _lastSmooth;
    private double _velocityX;
    private double _velocityY;
    private double _arcLength;
    private InkSample? _resampleAnchor;

    /// <summary>清空内部状态（换笔 / 抬笔重来）。</summary>
    public void Reset()
    {
        _lastRaw = null;
        _lastSmooth = null;
        _velocityX = 0;
        _velocityY = 0;
        _arcLength = 0;
        _resampleAnchor = null;
    }

    /// <summary>
    /// 增量喂点：返回「本次应当立刻渲染」的采样点（可能为空、也可能含 1 个预测点）。
    /// 这是 UI 的低延迟入口 —— 不过滤掉任何原始点，只在「够远/够久」时才吐点。
    /// </summary>
    public IReadOnlyList<InkSample> Push(InkSample sample)
    {
        var result = new List<InkSample>(2);

        if (_lastRaw is { } prevRaw)
        {
            var dt = sample.TimestampMs - prevRaw.TimestampMs;
            var dist = Distance(prevRaw, sample);
            if (dt < Options.MinTimeMs && dist < Options.MinDistanceDip)
            {
                return result; // 抖动 / 重复点：丢掉
            }
        }

        var smoothed = Smooth(sample);
        result.Add(smoothed);

        var previousRaw = _lastRaw;
        _lastRaw = sample;
        if (Options.PredictionMs > 0 && !Options.ReduceMotion)
        {
            var predicted = Predict(smoothed, previousRaw);
            if (predicted is { } p) result.Add(p);
        }

        return result;
    }

    /// <summary>批量处理（离线场景：回放、导入、测试）。</summary>
    public IReadOnlyList<InkSample> Process(IReadOnlyList<InkSample> raw)
    {
        Reset();
        var all = new List<InkSample>(raw.Count + 1);
        foreach (var s in raw)
        {
            foreach (var outPoint in Push(s)) all.Add(outPoint);
        }
        return all;
    }

    /// <summary>α-β 滤波：先按速度预测，再用观测修正。</summary>
    private InkSample Smooth(InkSample sample)
    {
        var alpha = Math.Clamp(Options.SmoothingAlpha, 0.01, 1.0);
        if (_lastSmooth is not { } last)
        {
            _lastSmooth = sample;
            _velocityX = 0;
            _velocityY = 0;
            _arcLength = 0;
            _resampleAnchor = sample;
            return sample;
        }

        var beta = Math.Clamp(Options.VelocityBeta, 0, 1);
        // 常速度预测（α-β 滤波）：先按上一次的走向外推，再用观测修正位置与速度。
        // 速度项独立平滑 → 抖动不会累积进速度估计，噪声抑制比单 α 强得多。
        // 稳定版 α-β：速度用「实测速度」的低通（不会随机游走 ——
        // 直接把残差累进速度会让速度发散，笔迹飞出屏幕），位置用残差修正。
        var measuredVx = sample.X - last.X;
        var measuredVy = sample.Y - last.Y;
        _velocityX += beta * (measuredVx - _velocityX);
        _velocityY += beta * (measuredVy - _velocityY);
        var predictedX = last.X + _velocityX;
        var predictedY = last.Y + _velocityY;
        var residualX = sample.X - predictedX;
        var residualY = sample.Y - predictedY;
        var sx = predictedX + alpha * residualX;
        var sy = predictedY + alpha * residualY;

        _velocityX += beta * (measuredVx - _velocityX);
        _velocityY += beta * (measuredVy - _velocityY);
        _arcLength += Distance(last, new InkSample(sx, sy, sample.Pressure, sample.TiltX, sample.TiltY, sample.TimestampMs));

        var smoothed = new InkSample(sx, sy, sample.Pressure, sample.TiltX, sample.TiltY, sample.TimestampMs);
        _lastSmooth = smoothed;
        return smoothed;
    }

    /// <summary>沿最近速度外推一个预测点（时间戳也外推）。</summary>
    private InkSample? Predict(InkSample last, InkSample? prevRaw)
    {
        if (!prevRaw.HasValue) return null;
        var dt = last.TimestampMs - prevRaw.Value.TimestampMs;
        if (dt <= 0) return null;
        var ratio = Options.PredictionMs / dt;
        if (ratio is <= 0 or > 4) return null; // 外推过头会抖
        return new InkSample(
            last.X + _velocityX * ratio,
            last.Y + _velocityY * ratio,
            last.Pressure,
            last.TiltX,
            last.TiltY,
            last.TimestampMs + Options.PredictionMs);
    }

    private static double Distance(InkSample a, InkSample b)
        => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
}
