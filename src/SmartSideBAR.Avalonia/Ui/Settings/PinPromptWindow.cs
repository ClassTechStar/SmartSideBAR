// 课堂 PIN 输入窗（方案 §8）：设置窗的解锁门。
// 纯代码构建（一次性弹窗，不值得单开一个 axaml）。
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SmartSideBAR.Avalonia.Ui;
using SmartSideBAR.Core.Configuration;

namespace SmartSideBAR.Avalonia.Ui.Settings;

internal sealed class PinPromptWindow : Window
{
    private readonly SettingsLockService _service;
    private readonly ConfigService _config;
    private readonly TextBox _input;
    private readonly TextBlock _message;

    public PinPromptWindow(SettingsLockService service, ConfigService config)
    {
        _service = service;
        _config = config;

        Title = "解锁设置";
        Width = 360;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(AppTheme.ForSettings(config.Current.Appearance).Inset);

        _message = new TextBlock
        {
            Foreground = new SolidColorBrush(M3.Role(M3ColorRole.Error)),
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
        };

        _input = new TextBox
        {
            Watermark = "4~8 位数字",
            PasswordChar = '*',
            MaxLength = 8,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        _input.TextChanged += (_, _) => _message.Text = string.Empty;

        var unlock = new Button { Content = "解锁", IsDefault = true, MinWidth = 88 };
        unlock.Click += (_, _) => Submit();
        var cancel = new Button { Content = "取消", MinWidth = 88 };
        cancel.Click += (_, _) => Close(false);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(unlock);

        var stack = new StackPanel { Spacing = 12, Margin = new Thickness(20) };
        stack.Children.Add(new TextBlock
        {
            Text = "本机已启用课堂 PIN",
            FontSize = 15,
            FontWeight = FontWeight.SemiBold,
            Foreground = new SolidColorBrush(M3.Role(M3ColorRole.OnSurface)),
        });
        stack.Children.Add(new TextBlock
        {
            Text = "输入课堂 PIN 后才能修改设置。",
            FontSize = 12.5,
            Foreground = new SolidColorBrush(M3.Role(M3ColorRole.OnSurfaceVariant)),
        });
        stack.Children.Add(_input);
        stack.Children.Add(_message);
        stack.Children.Add(buttons);
        Content = stack;
    }

    /// <summary>解锁结果（无 owner 的模态路径用它回传）。</summary>
    public bool Unlocked { get; private set; }

    /// <summary>
    /// 弹出解锁窗；返回 true 表示已解锁。
    /// 有 owner 走真正的模态；没有 owner 时退化为独立窗口 + 关闭事件回传。
    /// </summary>
    public static async Task<bool> PromptAsync(
        SettingsLockService service, ConfigService config, Window? owner = null)
    {
        var window = new PinPromptWindow(service, config);
        if (owner is not null) return await window.ShowDialog<bool>(owner);

        var completion = new TaskCompletionSource<bool>();
        window.Closed += (_, _) => completion.TrySetResult(window.Unlocked);
        window.Show();
        return await completion.Task;
    }

    private void Submit()
    {
        var pin = _input.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(pin))
        {
            _message.Text = "请输入 PIN";
            return;
        }
        if (_service.TryUnlock(_config.Current, pin, out var error))
        {
            Unlocked = true;
            Close(true);
            return;
        }
        _message.Text = error ?? "PIN 不正确";
        _input.Text = string.Empty;
    }
}
