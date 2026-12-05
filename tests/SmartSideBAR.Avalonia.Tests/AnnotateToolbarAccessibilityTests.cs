// P1-E + 批注工具条回归：按钮必须真正接线（act → Click）且有 UIA 名称。
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using SmartSideBAR.Avalonia.Ui;

namespace SmartSideBAR.Avalonia.Tests;

public sealed class AnnotateToolbarAccessibilityTests
{
    private static AnnotateToolbar Build(InkCanvas ink) =>
        new(ink, save: () => { }, close: () => { }, saveInkOnly: () => { }, defaultColorIndex: 1);

    [AvaloniaFact]
    public void 工具条按钮点击可切换工具()
    {
        var ink = new InkCanvas();
        var toolbar = Build(ink);
        var buttons = toolbar.Host.Child!.GetVisualDescendants().OfType<Button>().ToList();
        Assert.NotEmpty(buttons);

        var eraser = buttons.First(b => AutomationProperties.GetName(b) == "擦");
        eraser.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        Assert.Equal(AnnotateTool.Eraser, ink.PeekTool());
    }

    [AvaloniaFact]
    public void 所有工具条按钮都有可读名称()
    {
        var ink = new InkCanvas();
        var toolbar = Build(ink);
        var buttons = toolbar.Host.Child!.GetVisualDescendants().OfType<Button>().ToList();

        Assert.All(buttons, b =>
            Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(b)),
                $"按钮 '{b.Content}' 缺少 UIA 名称"));
    }

    [AvaloniaFact]
    public void 展开级按钮同样接线且带名称()
    {
        var ink = new InkCanvas();
        var toolbar = Build(ink);
        var more = toolbar.Host.Child!.GetVisualDescendants().OfType<Button>()
            .First(b => AutomationProperties.GetName(b) == "⋯ 更多");
        more.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        var expanded = toolbar.Host.Child!.GetVisualDescendants().OfType<Button>().ToList();
        Assert.True(expanded.Count > 10);
        Assert.Contains(expanded, b => AutomationProperties.GetName(b) == "清空");
        Assert.All(expanded, b => Assert.False(string.IsNullOrWhiteSpace(AutomationProperties.GetName(b))));
    }
}
