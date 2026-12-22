// 墨迹引擎测试（方案 §6 / §7 / §10）：压感模型、平滑预测、硬件语义、双指仲裁、
// 边缘翻页、回放、设备画像。
using SmartSideBAR.Core.Ink;

namespace SmartSideBAR.Core.Tests;

public sealed class InkEngineTests
{
    // ---- 压力 → 宽度（§6.1）----

    [Fact]
    public void 压力越大笔画越粗()
    {
        var prev = 0.0;
        for (var p = 0.0; p <= 1.0; p += 0.05)
        {
            var f = StrokeModel.WidthFactor(p);
            Assert.True(f >= prev - 1e-9, $"压力 {p:0.00} 处宽度倍率回退了");
            prev = f;
        }
        Assert.Equal(StrokeModel.MinWidthFactor, StrokeModel.WidthFactor(0), 6);
        Assert.Equal(StrokeModel.MaxWidthFactor, StrokeModel.WidthFactor(1), 6);
        Assert.InRange(StrokeModel.WidthFactor(0.5), 0.99, 1.01);
    }

    [Fact]
    public void 笔宽随压力单调增()
    {
        var last = 0.0;
        for (var p = 0.0; p <= 1.0; p += 0.05)
        {
            var w = StrokeModel.Width(4, p);
            Assert.True(w >= last - 1e-9);
            last = w;
        }
    }

    // ---- 笔锋兜底（§6.3）----

    [Fact]
    public void 笔锋两端细中间满()
    {
        const int count = 20;
        const double p = 0.25;
        var start = StrokeModel.NibFactor(0, count, p, count / 2.0);
        var middle = StrokeModel.NibFactor(count / 2, count, p, count / 2.0);
        var end = StrokeModel.NibFactor(count - 1, count, p, count / 2.0);

        Assert.True(start < middle, "起笔应比中段细");
        Assert.True(end < middle, "收笔应比中段细");
        Assert.Equal(start, end, 6);
        Assert.InRange(start, 0.05, 0.12);
        Assert.InRange(middle, 0.2, 0.3); // 中段 = 基准压感，不被笔锋压低
    }

    [Fact]
    public void 速度越快压力因子越小()
    {
        var slow = StrokeModel.SpeedFactor(0.01);
        var mid = StrokeModel.SpeedFactor(0.1);
        var fast = StrokeModel.SpeedFactor(1.0);
        Assert.True(slow > mid);
        Assert.True(mid > fast);
    }

    [Fact]
    public void 有真实压感时笔锋只做微调()
    {
        var withPressure = StrokeModel.ResolvePressureFactor(
            NibMode.Pressure, true, 0.9, 0.5, 0, 20);
        var off = StrokeModel.ResolvePressureFactor(NibMode.Off, true, 0.9, 0.5, 0, 20);
        Assert.Equal(0.9, off, 6);
        Assert.InRange(withPressure, 0.8, 1.0);
    }

    // ---- 平滑与预测（§6.2）----

    [Fact]
    public void 平滑把抖动压掉六成以上()
    {
        var raw = new List<InkSample>();
        var rnd = new Random(20261222);
        for (var i = 0; i < 150; i++)
        {
            var x = i * 4.0;
            var noise = (rnd.NextDouble() - 0.5) * 8;
            raw.Add(new InkSample(x, 50 + noise, 0.5, 0, 0, i * 8));
        }

        var smoothed = new StrokeModeler(new StrokeModelerOptions
        {
            MinDistanceDip = 0,
            MinTimeMs = 0,
            SampleSpacingDip = 0,
            PredictionMs = 0,
        }).Process(raw);

        // 抖动度量 = 高频起伏（二阶差分的平均绝对值）。
        // 因果平滑器压得掉的是高频成分；相对理想直线的偏差受滤波滞后限制，
        // 那是 ink-stroke-modeler 级的「笔迹拟合」才能进一步压的，本轮未做。
        var before = Roughness(raw.Select(s => s.Y).ToArray());
        var after = Roughness(smoothed.Select(s => s.Y).ToArray());
        Assert.True(after <= before * 0.4, $"高频起伏只降了 {1 - after / before:P0}（期望 ≥60%）");
    }

    private static double Roughness(IReadOnlyList<double> ys)
    {
        if (ys.Count < 3) return 0;
        var sum = 0.0;
        for (var i = 1; i < ys.Count - 1; i++) sum += Math.Abs(ys[i + 1] - 2 * ys[i] + ys[i - 1]);
        return sum / (ys.Count - 2);
    }

    [Fact]
    public void 平滑不偏离直线太多()
    {
        var raw = new List<InkSample>();
        for (var i = 0; i < 100; i++) raw.Add(new InkSample(i * 5.0, 30, 0.5, 0, 0, i * 8));
        var smoothed = new StrokeModeler(new StrokeModelerOptions { PredictionMs = 0 }).Process(raw);
        Assert.NotEmpty(smoothed);
        foreach (var s in smoothed) Assert.InRange(s.Y, 28, 32);
    }

    [Fact]
    public void 预测点只在预测窗口开启时出现()
    {
        var raw = new List<InkSample>();
        for (var i = 0; i < 10; i++) raw.Add(new InkSample(i * 5.0, 10, 0.5, 0, 0, i * 8));

        var withPredict = new StrokeModeler(new StrokeModelerOptions { PredictionMs = 6 }).Process(raw);
        var noPredict = new StrokeModeler(new StrokeModelerOptions { PredictionMs = 0 }).Process(raw);
        Assert.True(withPredict.Count > noPredict.Count, "开启预测后应多出预测点");

        var reduceMotion = new StrokeModeler(new StrokeModelerOptions
        {
            PredictionMs = 6,
            ReduceMotion = true,
        }).Process(raw);
        Assert.Equal(noPredict.Count, reduceMotion.Count);
    }

    [Fact]
    public void 输入过滤丢掉过近的点()
    {
        var modeler = new StrokeModeler(new StrokeModelerOptions
        {
            MinDistanceDip = 5,
            MinTimeMs = 10,
            PredictionMs = 0,
        });
        var out1 = modeler.Push(new InkSample(0, 0, 0.5, 0, 0, 0));
        var out2 = modeler.Push(new InkSample(1, 0, 0.5, 0, 0, 2)); // 太近太短 → 丢
        var out3 = modeler.Push(new InkSample(20, 0, 0.5, 0, 0, 30));
        Assert.Single(out1);
        Assert.Empty(out2);
        Assert.Single(out3);
    }

    [Fact]
    public void 处理千点在一帧预算内()
    {
        var raw = new List<InkSample>();
        for (var i = 0; i < 1000; i++) raw.Add(new InkSample(i * 1.5, 20 + (i % 7), 0.5, 0, 0, i * 4));
        var modeler = new StrokeModeler();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        modeler.Process(raw);
        sw.Stop();
        // 目标 p95 ≤ 16ms/帧；这里给 10 倍余量仍应远低于一帧
        Assert.True(sw.ElapsedMilliseconds < 160, $"1000 点处理用了 {sw.ElapsedMilliseconds}ms");
    }

    // ---- 硬件语义（§6.4）----

    [Fact]
    public void 笔身反转按笔画擦()
    {
        var s = new InkPointerSample(InkInputRole.InvertedPen, 0, 0, 0.5, 0, 0, 0, 0);
        Assert.Equal(InkInteraction.StrokeErase, InputSemantics.Classify(s));

        var off = new InputSemanticsOptions { EnablePenBarrelErase = false };
        Assert.Equal(InkInteraction.Ignore, InputSemantics.Classify(s, off));
    }

    [Fact]
    public void 橡皮笔尖按笔画擦()
    {
        var s = new InkPointerSample(InkInputRole.EraserTip, 0, 0, 0.5, 0, 0, 0, 0);
        Assert.Equal(InkInteraction.StrokeErase, InputSemantics.Classify(s));
    }

    [Fact]
    public void 笔与鼠标正常书写()
    {
        Assert.Equal(InkInteraction.Write,
            InputSemantics.Classify(new InkPointerSample(InkInputRole.Pen, 0, 0, 0.5, 0, 0, 0, 0)));
        Assert.Equal(InkInteraction.Write,
            InputSemantics.Classify(new InkPointerSample(InkInputRole.Mouse, 0, 0, 0.5, 0, 0, 0, 0)));
    }

    [Fact]
    public void 倾斜笔尖精确擦()
    {
        var s = new InkPointerSample(InkInputRole.Touch, 0, 0, 0.5, 0.05, 60, 0, 0);
        Assert.Equal(InkInteraction.PreciseErase, InputSemantics.Classify(s));
    }

    [Fact]
    public void 手掌面积够大且持续够久才范围擦()
    {
        var options = new InputSemanticsOptions { EnablePalmErase = true, PalmMinDurationMs = 100 };
        var tracker = new PalmTracker(options);
        var big = new InkPointerSample(InkInputRole.Touch, 0, 0, 0.2, 0.8, 0, 0, 0);

        Assert.Equal(InkInteraction.Ignore, tracker.Classify(big));          // 刚落下：还没持续够久
        Assert.Equal(InkInteraction.AreaErase, tracker.Classify(big with { TimestampMs = 200 }));

        var disabled = new PalmTracker(new InputSemanticsOptions { EnablePalmErase = false });
        Assert.Equal(InkInteraction.Ignore, disabled.Classify(big with { TimestampMs = 500 }));
    }

    [Fact]
    public void 手掌默认关闭()
    {
        var tracker = new PalmTracker();
        var big = new InkPointerSample(InkInputRole.Touch, 0, 0, 0.2, 0.9, 0, 0, 0);
        Assert.Equal(InkInteraction.Ignore, tracker.Classify(big with { TimestampMs = 999 }));
    }

    // ---- 双指仲裁（§6.5）----

    [Fact]
    public void 第二触点来得太快就取消当前单笔()
    {
        var gate = new TwoFingerGate(cancelWindowMs: 80);
        gate.OnDown(1, 0, 0, 0);
        gate.OnDown(2, 10, 0, 30); // 30ms 内 → 取消单笔
        Assert.True(gate.ShouldCancelActiveStroke);
        Assert.True(gate.IsGesture);
    }

    [Fact]
    public void 第二触点来得晚就不取消()
    {
        var gate = new TwoFingerGate(cancelWindowMs: 80);
        gate.OnDown(1, 0, 0, 0);
        gate.OnDown(2, 10, 0, 200);
        Assert.False(gate.ShouldCancelActiveStroke);
        Assert.True(gate.IsGesture);
    }

    [Fact]
    public void 抬起后手势状态复位()
    {
        var gate = new TwoFingerGate();
        gate.OnDown(1, 0, 0, 0);
        gate.OnDown(2, 0, 0, 10);
        gate.OnUp(2);
        gate.OnUp(1);
        Assert.False(gate.IsGesture);
        Assert.False(gate.ShouldCancelActiveStroke);
    }

    // ---- 边缘翻页（§7.5）----

    [Fact]
    public void 边缘区方向判定()
    {
        Assert.Equal(-1, EdgePageTurn.DirectionFor(20, 1920));
        Assert.Equal(1, EdgePageTurn.DirectionFor(1900, 1920));
        Assert.Equal(0, EdgePageTurn.DirectionFor(960, 1920));
    }

    [Fact]
    public void 边缘宽度可配()
    {
        Assert.Equal(0, EdgePageTurn.DirectionFor(80, 1920, 48));
        Assert.Equal(-1, EdgePageTurn.DirectionFor(20, 1920, 48));
    }

    // ---- 回放（§7.6）----

    [Fact]
    public void 回放帧按时间戳排延迟()
    {
        var samples = new List<InkSample>
        {
            new(0, 0, 0.5, 0, 0, 0),
            new(10, 0, 0.5, 0, 0, 100),
            new(20, 0, 0.5, 0, 0, 200),
        };
        var frames = InkReplay.Build(samples);
        Assert.Equal(3, frames.Count);
        Assert.Equal(0, frames[0].DelayMs, 6);
        Assert.Equal(100, frames[1].DelayMs, 6);
    }

    [Fact]
    public void 回放倍速改变总时长()
    {
        var samples = new List<InkSample>();
        for (var i = 0; i <= 10; i++) samples.Add(new InkSample(i, 0, 0.5, 0, 0, i * 100));
        var normal = InkReplay.TotalDuration(samples, 1.0);
        var fast = InkReplay.TotalDuration(samples, 2.0);
        Assert.True(fast < normal);
        Assert.Equal(normal.TotalMilliseconds / 2, fast.TotalMilliseconds, 3);
    }

    // ---- 设备画像（§10.1）----

    [Fact]
    public void 设备画像覆盖四类输入()
    {
        Assert.Equal(InkDeviceKind.Mouse, InputProfiles.For(InkDeviceKind.Mouse).Kind);
        Assert.Equal(InkDeviceKind.Touch, InputProfiles.For(InkDeviceKind.Touch).Kind);
        Assert.Equal(InkDeviceKind.Stylus, InputProfiles.For(InkDeviceKind.Stylus).Kind);
        Assert.Equal(InkDeviceKind.Tablet, InputProfiles.For(InkDeviceKind.Tablet).Kind);
    }

    [Fact]
    public void 自动识别优先数位板()
    {
        Assert.Equal(InkDeviceKind.Tablet, InputProfiles.Detect(true, true, true).Kind);
        Assert.Equal(InkDeviceKind.Stylus, InputProfiles.Detect(true, false, false).Kind);
        Assert.Equal(InkDeviceKind.Touch, InputProfiles.Detect(false, true, false).Kind);
        Assert.Equal(InkDeviceKind.Mouse, InputProfiles.Detect(false, false, false).Kind);
    }

    [Fact]
    public void 鼠标不预测屏幕笔会预测()
    {
        Assert.Equal(0, InputProfiles.Mouse.ToModelerOptions().PredictionMs, 6);
        Assert.True(InputProfiles.Stylus.ToModelerOptions().PredictionMs > 0);
    }

    [Fact]
    public void 机型预设能覆盖画像参数()
    {
        var preset = DevicePresets.SeewoGen6;
        var profile = preset.Apply(InputProfiles.Stylus);
        Assert.Equal(preset.PalmAreaThreshold, profile.PalmAreaThreshold, 6);
        Assert.True(profile.EnablePalmErase);
        Assert.True(preset.BlockFloatingBar);
    }
}
