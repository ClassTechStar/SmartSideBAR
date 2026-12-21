// smartsidebar:// 协议注册（Windows 层，方案 §12.5）。
// 幂等：命令没变就不重写（沿用 Luminalium 的 register_url_protocol 做法）。
// 作用域限于 HKCU（当前用户），不需要管理员权限。
using Microsoft.Win32;
using SmartSideBAR.Core.Actions;

namespace SmartSideBAR.Windows.Shell;

public interface IUrlProtocolRegistrar
{
    bool IsRegistered();

    /// <summary>确保协议已注册。返回 false 时 reason 给出可读原因。</summary>
    bool EnsureRegistered(out string? reason);
}

public sealed class UrlProtocolRegistrar : IUrlProtocolRegistrar
{
    private const string ClassesRoot = @"SoftwareClasses";
    private const string SchemeKey = SmartSidebarUriPolicy.Scheme;

    public bool IsRegistered()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                $@"{ClassesRoot}{SchemeKey}shellopencommand");
            return key?.GetValue(null) is string command && command.Length > 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public bool EnsureRegistered(out string? reason)
    {
        reason = null;
        var exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe))
        {
            reason = "当前进程路径不可用，无法注册协议";
            return false;
        }

        var desired = UrlProtocolCommand.Build(exe);
        try
        {
            using var scheme = Registry.CurrentUser.CreateSubKey($@"{ClassesRoot}{SchemeKey}");
            if (scheme is null)
            {
                reason = "无法创建协议注册表项";
                return false;
            }
            scheme.SetValue(null, $"URL:SmartSideBAR Protocol");
            scheme.SetValue("URL Protocol", string.Empty);

            using var command = scheme.CreateSubKey(@"shellopencommand");
            if (command is null)
            {
                reason = "无法创建协议命令项";
                return false;
            }

            // 幂等：命令没变就别动注册表（避免每次启动都写一次）
            if (command.GetValue(null) is string current && !UrlProtocolCommand.NeedsRewrite(current, exe))
                return true;

            command.SetValue(null, desired);
            return true;
        }
        catch (Exception ex)
        {
            reason = $"注册失败: {ex.Message}";
            return false;
        }
    }
}

/// <summary>协议命令行的构造与比较（纯逻辑，便于单测）。</summary>
public static class UrlProtocolCommand
{
    /// <summary>标准命令：把 URL 作为第一个参数传给程序。</summary>
    public static string Build(string executablePath)
        => $"\"{executablePath}\" \"%1\"";

    /// <summary>命令是否需要重写（路径变了或未设置）。</summary>
    public static bool NeedsRewrite(string? currentCommand, string executablePath)
    {
        if (string.IsNullOrWhiteSpace(currentCommand)) return true;
        return !string.Equals(currentCommand.Trim(), Build(executablePath), StringComparison.OrdinalIgnoreCase);
    }
}
