# ADR-M6：输入法切换直调 Win32，不起 PowerShell 守护进程

- 状态：已定（已落代码）
- 相关代码：`src/SmartSideBAR.Windows/Input/ImeService.cs`、`Core/Input/ImeBadge.cs`、`SidekickConfig.ImeConfig`

## 背景

v1.2.0（Electron 版）切换中英文输入法靠一个常驻 PowerShell 守护进程：UI 发指令，脚本调系统接口，
再回读状态。实测一次切换要几十毫秒，热键按下后有明显延迟；守护进程本身还要处理崩溃重启与残留。

## 决定

Avalonia 版在 Windows 层直接调 Win32 键盘布局 API，线程内同步完成：

1. `GetKeyboardLayouts()` 枚举已安装布局，按主语言 ID 找目标（`0x0004` 中文 / `0x0009` 英文）；
2. 由 HKL（高 4 位设备、低 4 位语言）拼出 8 位十六进制 KLID，先 `LoadKeyboardLayout(KLF_ACTIVATE)`
   确保布局已加载；
3. 对前台窗口 `PostMessage(WM_INPUTLANGCHANGEREQUEST)` 广播切换请求；
4. 切换成功后经 `IEventBus` 发 `ImeChanged`，角标文案统一由 Core 纯函数 `ImeBadge.Format` 生成。

`config.ime.slot1/slot2` 描述期望的中/英布局名，`fallbackSwap` 决定找不到目标语言时的行为。

## 代价

1. **只能操作已安装布局**：目标语言根本没装时无法凭空加载，只能按 `fallbackSwap` 的轮换语义
   （切到「与当前不同的第一个布局」）退而求其次。
2. **PostMessage 是请求不是命令**：目标窗口不响应 `WM_INPUTLANGCHANGEREQUEST` 时返回失败，
   调用方必须按布尔返回值处理，不能假定成功。
3. **按位解析布局 ID**：语言 ID 取 `lang & 0x3FF`，位运算写错会把日文/韩文误判成中文，
   因此状态判定集中在 `FromHkl` 一处，不做第二份实现。

## 变更记录

- 2026-12：随第二轮优化落地；`ime.hotkey` 从硬编码改为配置项（原来设置界面不落盘）。
