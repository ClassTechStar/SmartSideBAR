using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;

namespace SmartSideBAR.Core.Localization;

/// <summary>单个语言的字符串表（构造后只读）。</summary>
public sealed class StringTable
{
    private readonly ReadOnlyDictionary<string, string> _entries;

    public StringTable(UiLanguage language, IReadOnlyDictionary<string, string> entries)
    {
        Language = language;
        _entries = new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(entries));
    }

    /// <summary>该表对应的语言。</summary>
    public UiLanguage Language { get; }

    /// <summary>完整键值表（只读）。</summary>
    public IReadOnlyDictionary<string, string> Entries => _entries;

    /// <summary>键集合。</summary>
    public IReadOnlyCollection<string> Keys => _entries.Keys;

    /// <summary>按键取值。</summary>
    public bool TryGet(string key, [NotNullWhen(true)] out string? value) => _entries.TryGetValue(key, out value);

    /// <summary>是否含该键。</summary>
    public bool ContainsKey(string key) => _entries.ContainsKey(key);
}

/// <summary>三张语言表（同一文件内维护；键集合必须完全一致，由 UiStringsTests 保证）。</summary>
public static class StringTables
{
    /// <summary>简体中文（默认）。</summary>
    public static readonly StringTable ZhCn = new(UiLanguage.ZhCn, new Dictionary<string, string>
    {
        ["present.prevPage"] = "上一页",
        ["present.nextPage"] = "下一页",
        ["present.firstPage"] = "首页",
        ["present.lastPage"] = "末页",
        ["present.blackScreen"] = "黑屏",
        ["present.whiteScreen"] = "白屏",
        ["present.endPresent"] = "结束放映",
        ["present.totalSlides"] = "幻灯片总数",
        ["present.currentPage"] = "当前页",
        ["present.gotoPage"] = "跳转到指定页",
        ["present.gotoPageFormat"] = "跳转到第 {0} 页",
        ["present.thumbnail"] = "缩略图",
        ["present.unsupported"] = "能力不足",
        ["present.notDetected"] = "未检测到放映",
        ["present.finished"] = "放映已结束",
        ["spotlight.title"] = "聚光灯",
        ["spotlight.magnifier"] = "放大镜",
        ["spotlight.transparent"] = "透明聚光",
        ["spotlight.demoFrame"] = "演示框",
        ["spotlight.focusGuide"] = "焦点引导",
        ["spotlight.magnifyFactor"] = "放大倍数",
        ["spotlight.turnOff"] = "关闭聚光",
        ["spotlight.magnifyFactorValue"] = "当前放大倍数 {0} 倍",
        ["pin.title"] = "固定",
        ["pin.add"] = "添加固定项",
        ["pin.app"] = "固定程序",
        ["pin.folder"] = "固定文件夹",
        ["pin.media"] = "固定媒体",
        ["pin.openFailed"] = "打开失败",
        ["pin.scriptBlocked"] = "脚本类扩展名已禁止",
        ["lock.title"] = "设置锁",
        ["lock.pinPrompt"] = "输入课堂 PIN",
        ["lock.pinWrong"] = "PIN 错误",
        ["lock.lockedOut"] = "连续失败已锁定",
        ["lock.countdown"] = "锁定倒计时 {0} 秒",
        ["lock.unlock"] = "解锁",
        ["lock.pinNotSet"] = "未设置 PIN",
        ["drop.launch"] = "拖放启动",
        ["drop.unsupported"] = "不支持拖放",
        ["drop.tooLarge"] = "文件过大",
        ["drop.exeBlocked"] = "可执行类文件不允许拖放",
        ["common.ok"] = "确定",
        ["common.cancel"] = "取消",
        ["common.save"] = "保存",
        ["common.close"] = "关闭",
        ["common.loading"] = "加载中",
        ["common.empty"] = "暂无数据",
        ["common.retry"] = "重试",
        ["common.hint"] = "提示",
        ["common.warning"] = "警告",
        ["common.error"] = "错误",
        ["common.success"] = "成功",
        ["common.fileTooLarge"] = "文件过大（{0}）",
        ["common.count"] = "共 {0} 项",
        ["common.seconds"] = "{0} 秒",
    });

    /// <summary>繁体中文。</summary>
    public static readonly StringTable ZhTw = new(UiLanguage.ZhTw, new Dictionary<string, string>
    {
        ["present.prevPage"] = "上一頁",
        ["present.nextPage"] = "下一頁",
        ["present.firstPage"] = "首頁",
        ["present.lastPage"] = "末頁",
        ["present.blackScreen"] = "黑屏",
        ["present.whiteScreen"] = "白屏",
        ["present.endPresent"] = "結束放映",
        ["present.totalSlides"] = "幻燈片總數",
        ["present.currentPage"] = "目前頁碼",
        ["present.gotoPage"] = "跳至指定頁",
        ["present.gotoPageFormat"] = "跳至第 {0} 頁",
        ["present.thumbnail"] = "縮圖",
        ["present.unsupported"] = "能力不足",
        ["present.notDetected"] = "未偵測到放映",
        ["present.finished"] = "放映已結束",
        ["spotlight.title"] = "聚光燈",
        ["spotlight.magnifier"] = "放大鏡",
        ["spotlight.transparent"] = "透明聚光",
        ["spotlight.demoFrame"] = "演示框",
        ["spotlight.focusGuide"] = "焦點引導",
        ["spotlight.magnifyFactor"] = "放大倍數",
        ["spotlight.turnOff"] = "關閉聚光",
        ["spotlight.magnifyFactorValue"] = "目前放大倍數 {0} 倍",
        ["pin.title"] = "固定",
        ["pin.add"] = "新增固定項",
        ["pin.app"] = "固定程式",
        ["pin.folder"] = "固定資料夾",
        ["pin.media"] = "固定媒體",
        ["pin.openFailed"] = "開啟失敗",
        ["pin.scriptBlocked"] = "腳本類副檔名已禁止",
        ["lock.title"] = "設定鎖",
        ["lock.pinPrompt"] = "輸入課堂 PIN",
        ["lock.pinWrong"] = "PIN 錯誤",
        ["lock.lockedOut"] = "連續失敗已鎖定",
        ["lock.countdown"] = "鎖定倒數 {0} 秒",
        ["lock.unlock"] = "解鎖",
        ["lock.pinNotSet"] = "未設定 PIN",
        ["drop.launch"] = "拖放啟動",
        ["drop.unsupported"] = "不支援拖放",
        ["drop.tooLarge"] = "檔案過大",
        ["drop.exeBlocked"] = "可執行檔不允許拖放",
        ["common.ok"] = "確定",
        ["common.cancel"] = "取消",
        ["common.save"] = "儲存",
        ["common.close"] = "關閉",
        ["common.loading"] = "載入中",
        ["common.empty"] = "暫無資料",
        ["common.retry"] = "重試",
        ["common.hint"] = "提示",
        ["common.warning"] = "警告",
        ["common.error"] = "錯誤",
        ["common.success"] = "成功",
        ["common.fileTooLarge"] = "檔案過大（{0}）",
        ["common.count"] = "共 {0} 項",
        ["common.seconds"] = "{0} 秒",
    });

    /// <summary>英文。</summary>
    public static readonly StringTable En = new(UiLanguage.En, new Dictionary<string, string>
    {
        ["present.prevPage"] = "Previous page",
        ["present.nextPage"] = "Next page",
        ["present.firstPage"] = "First page",
        ["present.lastPage"] = "Last page",
        ["present.blackScreen"] = "Black screen",
        ["present.whiteScreen"] = "White screen",
        ["present.endPresent"] = "End presentation",
        ["present.totalSlides"] = "Total slides",
        ["present.currentPage"] = "Current page",
        ["present.gotoPage"] = "Go to page",
        ["present.gotoPageFormat"] = "Go to page {0}",
        ["present.thumbnail"] = "Thumbnails",
        ["present.unsupported"] = "Capability unavailable",
        ["present.notDetected"] = "No presentation detected",
        ["present.finished"] = "Presentation has ended",
        ["spotlight.title"] = "Spotlight",
        ["spotlight.magnifier"] = "Magnifier",
        ["spotlight.transparent"] = "Transparent spotlight",
        ["spotlight.demoFrame"] = "Presentation frame",
        ["spotlight.focusGuide"] = "Focus guide",
        ["spotlight.magnifyFactor"] = "Magnification factor",
        ["spotlight.turnOff"] = "Turn off spotlight",
        ["spotlight.magnifyFactorValue"] = "Magnification {0}x",
        ["pin.title"] = "Pin",
        ["pin.add"] = "Add pinned item",
        ["pin.app"] = "Pinned app",
        ["pin.folder"] = "Pinned folder",
        ["pin.media"] = "Pinned media",
        ["pin.openFailed"] = "Failed to open",
        ["pin.scriptBlocked"] = "Script extensions are blocked",
        ["lock.title"] = "Settings lock",
        ["lock.pinPrompt"] = "Enter class PIN",
        ["lock.pinWrong"] = "Incorrect PIN",
        ["lock.lockedOut"] = "Locked after repeated failures",
        ["lock.countdown"] = "Lock countdown {0}s",
        ["lock.unlock"] = "Unlock",
        ["lock.pinNotSet"] = "PIN not set",
        ["drop.launch"] = "Launch by drag and drop",
        ["drop.unsupported"] = "Drag and drop not supported",
        ["drop.tooLarge"] = "File is too large",
        ["drop.exeBlocked"] = "Executable files cannot be dropped",
        ["common.ok"] = "OK",
        ["common.cancel"] = "Cancel",
        ["common.save"] = "Save",
        ["common.close"] = "Close",
        ["common.loading"] = "Loading",
        ["common.empty"] = "No data",
        ["common.retry"] = "Retry",
        ["common.hint"] = "Notice",
        ["common.warning"] = "Warning",
        ["common.error"] = "Error",
        ["common.success"] = "Success",
        ["common.fileTooLarge"] = "File is too large ({0})",
        ["common.count"] = "{0} items",
        ["common.seconds"] = "{0}s",
    });
}
