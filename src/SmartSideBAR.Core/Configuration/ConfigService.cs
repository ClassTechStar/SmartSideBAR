// 三层合并 (附录 B.2): 默认 → ProgramData → 用户层
// 语义对齐 v1.2.0 services/config.ts: deepMerge(null 值跳过) / 未知字段保留 / migrateConfig /
// {Pictures} 路径展开 / appearance+floatBall 钳制。持久化以 JsonNode 为准以保留未知字段。
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using SmartSideBAR.Core.Messaging;

namespace SmartSideBAR.Core.Configuration;

public sealed record ConfigPaths(
    string UserConfigPath,
    string ProgramDataConfigPath,
    string? LegacyUserConfigPath,
    string? LegacyProgramDataConfigPath)
{
    /// <summary>生产路径: %APPDATA%\SmartSideBAR + %ProgramData%\SmartSideBAR;
    /// 遗留兼容: 开发态 %APPDATA%\smartsidebar (package.json name) 与 %ProgramData%\SeewoSidekick。</summary>
    public static ConfigPaths CreateDefault()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var programData = Environment.GetEnvironmentVariable("ProgramData") ?? @"C:\ProgramData";
        return new ConfigPaths(
            UserConfigPath: Path.Combine(appData, "SmartSideBAR", "config.json"),
            ProgramDataConfigPath: Path.Combine(programData, "SmartSideBAR", "config.json"),
            LegacyUserConfigPath: Path.Combine(appData, "smartsidebar", "config.json"),
            LegacyProgramDataConfigPath: Path.Combine(programData, "SeewoSidekick", "config.json"));
    }
}

public sealed record ConfigChanged(SidekickConfig Snapshot);

/// <summary>
/// 一处配置变更 (ApplyMany 入参)。From&lt;T&gt; 走与 Set&lt;T&gt; 相同的源生成序列化。
/// </summary>
public readonly record struct ConfigChange(string Path, JsonNode? Value)
{
    public static ConfigChange From<T>(string path, T value) =>
        new(path, value is null
            ? null
            : value is JsonNode n
                ? n
                : JsonSerializer.SerializeToNode(value, typeof(T), ConfigJsonContext.Default.Options));
}

public sealed class ConfigService(
    ConfigPaths paths,
    IEventBus? bus = null,
    ILogger<ConfigService>? log = null,
    IPolicyTrustEvaluator? policyTrust = null,
    bool asyncPersist = false,
    int asyncPersistDelayMs = 100) : IDisposable
{
    private readonly object _gate = new();
    private JsonNode _root = new JsonObject();
    private SidekickConfig _current = new();

    // A1: 交互路径异步落盘。默认关闭（测试与命令行保持同步语义），
    // 应用启动时开启：内存生效 → 立即广播 → 后台防抖合并写盘。
    private readonly bool _asyncPersist = asyncPersist;
    private readonly int _asyncPersistDelayMs = Math.Max(0, asyncPersistDelayMs);
    private readonly object _persistGate = new();
    private readonly object _writeGate = new(); // 串行化所有落盘（同步路径与后台消费者）
    private JsonNode? _pendingRoot;
    private Timer? _persistTimer;
    // 白名单与默认值都以默认 schema 为准, 而不是当前 _root。
    // null 写入会删键, 若对照 _root 判断, 删除后该键本会话就永久不可再写。
    private HashSet<string>? _knownKeys;
    private JsonObject? _defaultRoot;

    /// <summary>P0-A: 最近一次加载的策略层是否可信（false = 已按不受信策略降级）。</summary>
    public bool LastPolicyUntrusted { get; private set; }

    /// <summary>
    /// 键级变更订阅与锁定键 (P1-4)。"policy." 段由 ProgramData 策略层下发,
    /// 用户层写入应被拒绝 —— 但仅在 OOBE 完成/跳过之后: 首启向导 (OobeWindow)
    /// 是该段的合法作者 (角色/偏好 → disabledModules), 完成前必须可写。
    /// 此前无条件上锁, OOBE 的策略写入被静默拒绝 (冒烟审计发现)。
    /// </summary>
    public ConfigSubscription Subscriptions { get; } = new();

    public SidekickConfig Current { get { lock (_gate) return _current; } }

    /// <summary>OOBE 完成后把 policy. 段交给管理员; 首启向导期间保持可写。</summary>
    private void ApplyOobePhaseLock()
    {
        if (Current.Oobe.Completed || Current.Oobe.Skipped)
        {
            Subscriptions.Lock("policy.");
        }
    }

    /// <summary>持久化根 (含未知字段)。直接改写请走 <see cref="Set"/> 以走白名单与落盘。</summary>
    internal JsonNode RootForTests { get { lock (_gate) return _root.DeepClone(); } }

    public void Load()
    {
        lock (_gate)
        {
            _root = JsonSerializer.SerializeToNode(CreateDefault(), ConfigJsonContext.Default.SidekickConfig)!.DeepClone();

            // 层2 策略层: 新目录优先, 不存在则兼容读取 SeewoSidekick (附录 B.3)
            var policyPath = File.Exists(paths.ProgramDataConfigPath)
                ? paths.ProgramDataConfigPath
                : paths.LegacyProgramDataConfigPath;
            LastPolicyUntrusted = false;
            if (policyPath is not null && File.Exists(policyPath))
            {
                // P0-A: 策略层只有由管理员/系统拥有时才作为锁定依据。
                // 普通用户可写的 ProgramData 文件不能当真 —— 仍读取会给出"已锁"的错觉。
                if (policyTrust is not null && !policyTrust.IsTrusted(policyPath))
                {
                    LastPolicyUntrusted = true;
                    log?.LogWarning("[Config] 策略层属主不可信, 已降级为不受信策略并忽略: {Path}", policyPath);
                }
                else
                {
                    // 读取兜底: 同步盘/杀毒软件占用会抛 IOException, 不兜底就是启动即崩
                    var policyText = TryReadFile(policyPath);
                    if (policyText is not null && TryParseNode(policyText, out var policy))
                    {
                        if (policy is JsonObject policyObj) DeepMerge((JsonObject)_root, policyObj);
                        log?.LogInformation("[Config] 已加载策略层 {Path}", policyPath);
                    }
                    else log?.LogWarning("[Config] 策略层读取/解析失败, 忽略: {Path}", policyPath);
                }
            }

            // 层3 用户层: 首启执行旧 userData 迁移 (旧文件 → 新路径, 旧文件改名 .migrated.bak)
            EnsureUserConfigMigrated();
            if (File.Exists(paths.UserConfigPath))
            {
                var userText = TryReadFile(paths.UserConfigPath);
                if (userText is not null && TryParseNode(userText, out var user))
                {
                    if (user is JsonObject userObj) DeepMerge((JsonObject)_root, userObj);
                    log?.LogInformation("[Config] 已加载用户配置 {Path}", paths.UserConfigPath);
                }
                else
                {
                    // 借鉴 Flow.Launcher JsonStorage: 主文件损坏时自动回退 .bak,
                    // 而不是直接丢掉用户全部配置 —— 课堂上配置坏了等于功能全没。
                    if (TryLoadUserBackupNoLock(out var restored))
                    {
                        DeepMerge((JsonObject)_root, restored);
                        log?.LogWarning("[Config] 用户配置解析失败, 已从备份恢复: {Path}", BackupPath);
                    }
                    else log?.LogWarning("[Config] 用户配置读取/解析失败, 使用默认值: {Path}", paths.UserConfigPath);
                }
            }
            else
            {
                SaveUserConfigNoLock();
                log?.LogInformation("[Config] 已创建默认用户配置");
            }

            RefreshTypedNoLock();

            // F8/migrateConfig: version 落后时迁移并落盘
            var fromVersion = _current.Version;
            if (fromVersion < SidekickConfig.CurrentVersion)
            {
                _root["version"] = SidekickConfig.CurrentVersion;
                RefreshTypedNoLock();
                SaveUserConfigNoLock();
                log?.LogInformation("[Config] 配置 schema v{From} → v{To} 迁移完成",
                    fromVersion, SidekickConfig.CurrentVersion);
            }

            bus?.Publish(new ConfigChanged(_current));
            ApplyOobePhaseLock(); // OOBE 完成态变化 → policy. 锁相位刷新
        }
    }

    /// <summary>按点分路径写入 (如 "capture.format" / "reminderSound.volume")。
    /// B3: 键白名单, 路径必须在默认 schema 中存在; 成功后落盘并广播 ConfigChanged。</summary>
    public bool Set(string dotPath, JsonNode? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dotPath);
        lock (_gate)
        {
            if (!CanWriteNoLock(dotPath)) return false;
            ApplyValueNoLock(dotPath, value);

            RefreshTypedNoLock();
            // OOBE 完成态可能在会话中被写入 (首启向导): 锁相位必须随配置即时刷新,
            // 否则本会话 policy.* 仍可被配置导入覆盖, 直到重启才生效。
            ApplyOobePhaseLock();
            if (_asyncPersist)
            {
                // 先让 UI 看到变化，再交给后台写盘（防抖合并）
                QueuePersistNoLock();
                bus?.Publish(new ConfigChanged(_current));
                Subscriptions.Notify(dotPath);
                return true;
            }

            var ok = SaveUserConfigNoLock();
            if (ok)
            {
                bus?.Publish(new ConfigChanged(_current));
                // P1-4: 键级订阅(借鉴 CW2 的 _on_change 按路径下发)
                Subscriptions.Notify(dotPath);
            }
            return ok;
        }
    }

    /// <summary>
    /// 批量写入 (设置窗一次保存 20+ 键): 先按 SetIfChanged 语义过滤未变化项,
    /// 再整文件落盘一次、广播一次。避免"每个键一次序列化 + 备份 + 替换"的写放大。
    /// 未知键/锁定键逐键跳过 (与 Set 语义一致)。返回实际写入的键数。
    /// </summary>
    public int ApplyMany(IEnumerable<ConfigChange> changes)
    {
        lock (_gate)
        {
            var changed = new List<string>();
            foreach (var (path, value) in changes)
            {
                if (string.IsNullOrWhiteSpace(path)) continue;
                if (!CanWriteNoLock(path)) continue;
                if (JsonNode.DeepEquals(FindNodeNoLock(path), value)) continue;
                ApplyValueNoLock(path, value);
                changed.Add(path);
            }
            if (changed.Count == 0) return 0;

            RefreshTypedNoLock();
            ApplyOobePhaseLock();
            if (_asyncPersist)
            {
                QueuePersistNoLock();
                bus?.Publish(new ConfigChanged(_current));
                foreach (var path in changed) Subscriptions.Notify(path);
                return changed.Count;
            }

            if (!SaveUserConfigNoLock()) return 0;
            bus?.Publish(new ConfigChanged(_current));
            foreach (var path in changed) Subscriptions.Notify(path);
            return changed.Count;
        }
    }

    /// <summary>白名单 + 锁定键检查 (Set 与 ApplyMany 共用)。调用方必须持有 _gate。</summary>
    private bool CanWriteNoLock(string dotPath)
    {
        if (!IsKnownKey(dotPath))
        {
            log?.LogWarning("[Config] 拒绝写入未知配置键: {Key}", dotPath);
            return false;
        }
        var segments = dotPath.Split('.');
        // 锁定检查覆盖所有中间段 —— 手工构造的 {"policy":{}} 导入叶会产生精确键
        // "policy", 前缀锁 "policy." 匹配不到它, 一旦写入即抹掉整个策略子树
        for (var i = 1; i <= segments.Length; i++)
        {
            if (Subscriptions.IsLocked(string.Join('.', segments[..i])))
            {
                // P1-4 文档承诺的「policy. 段用户层写入拒绝」此前只在 UI 调用点拦截
                log?.LogWarning("[Config] 键被锁定, 拒绝写入: {Key}", dotPath);
                return false;
            }
        }
        return true;
    }

    /// <summary>把值写进 JSON 根 (白名单已保证路径存在)。调用方必须持有 _gate。</summary>
    private void ApplyValueNoLock(string dotPath, JsonNode? value)
    {
        var segments = dotPath.Split('.');
        var node = _root;
        for (var i = 0; i < segments.Length - 1; i++)
        {
            // 白名单已保证路径在 schema 中存在; 这里只兜底未 Load 的空根
            if (node is not JsonObject obj) return;
            if (obj[segments[i]] is not JsonObject child)
            {
                child = new JsonObject();
                obj[segments[i]] = child;
            }
            node = child;
        }
        // JSON null 一律视为「恢复默认」: 写回 schema 默认值。
        // 不能删键 —— 源生成反序列化不执行 record 属性初始化器, 缺键会让 int 变 0,
        // 与"恢复默认"语义不符 (配置导出→导入的 "dir":null 闭环也依赖这里)。
        if (value is null || value.ToJsonString() == "null")
        {
            if (node is System.Text.Json.Nodes.JsonObject obj)
            {
                if (TryGetDefaultValue(segments, out var fallback)) obj[segments[^1]] = fallback?.DeepClone();
                else obj.Remove(segments[^1]);
            }
            else log?.LogWarning("[Config] null 写入目标非对象容器, 跳过: {Key}", dotPath);
        }
        else
        {
            node[segments[^1]] = value.DeepClone();
        }
    }

    public bool Set<T>(string dotPath, T value)
    {
        if (value is null) return Set(dotPath, (JsonNode?)null);
        var node = value is JsonNode n ? n : JsonSerializer.SerializeToNode(value, typeof(T), ConfigJsonContext.Default.Options);
        return Set(dotPath, node);
    }

    /// <summary>
    /// 仅在值确实变化时写入（借鉴 SidebarDiagnostics 的 SettingsModel.IsChanged 脏标记）。
    /// 每次 Set 都会落盘并广播，设置窗一次保存有二十来个键；未变化的键跳过可省掉
    /// 大量重复磁盘写与无意义的 ConfigChanged 广播。语义与 Set 完全一致。
    /// </summary>
    public bool SetIfChanged<T>(string dotPath, T value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dotPath);
        JsonNode? node = value is null
            ? null
            : value is JsonNode n ? n
            : JsonSerializer.SerializeToNode(value, typeof(T), ConfigJsonContext.Default.Options);

        bool changed;
        lock (_gate)
        {
            changed = !JsonNode.DeepEquals(FindNodeNoLock(dotPath), node);
        }
        return changed && Set(dotPath, node);
    }

    /// <summary>按键路径取当前根节点里的值；路径不存在或非对象容器时返回 null。</summary>
    private JsonNode? FindNodeNoLock(string dotPath)
    {
        var segments = dotPath.Split('.');
        JsonNode? node = _root;
        foreach (var segment in segments)
        {
            if (node is not JsonObject obj) return null;
            if (!obj.TryGetPropertyValue(segment, out node)) return null;
        }
        return node;
    }

    /// <summary>C1 语义: 变更检测落盘, 仅 reminders 内容实际变化时写盘。返回是否落盘。</summary>
    public bool SetRemindersIfChanged(IReadOnlyList<Reminder> reminders)
    {
        lock (_gate)
        {
            var before = JsonSerializer.Serialize(_current.Reminders, ConfigJsonContext.Default.Options);
            var after = JsonSerializer.Serialize(reminders, ConfigJsonContext.Default.Options);
            if (before == after) return false;
        }
        return Set("reminders", reminders);
    }

    // ---- 内部 ----

    private void EnsureUserConfigMigrated()
    {
        var legacy = paths.LegacyUserConfigPath;
        if (legacy is null || !File.Exists(legacy) || File.Exists(paths.UserConfigPath)) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(paths.UserConfigPath)!);
            File.Copy(legacy, paths.UserConfigPath);
            File.Move(legacy, legacy + ".migrated.bak");
            log?.LogInformation("[Config] 旧用户配置已迁移: {Legacy} → {New}", legacy, paths.UserConfigPath);
        }
        catch (Exception ex)
        {
            log?.LogWarning(ex, "[Config] 旧配置迁移失败, 将使用默认值");
        }
    }

    /// <summary>
    /// 容错反序列化: 单个字段类型不符 (手工编辑/互认文件写坏) 只丢弃该字段并重试,
    /// 不能整树回退默认值 —— 否则设置页全部显示默认, 一点保存用户的其余配置就被覆盖。
    /// </summary>
    private SidekickConfig DeserializeTolerant()
    {
        var root = _root.DeepClone();
        for (var attempt = 0; attempt < 8; attempt++)
        {
            try
            {
                return root.Deserialize(ConfigJsonContext.Default.SidekickConfig) ?? new SidekickConfig();
            }
            catch (JsonException ex) when (TryRepairBadPath(root, ex.Path))
            {
                log?.LogWarning("[Config] 重置类型不符的配置项 {Path}: {Message}", ex.Path, ex.Message);
            }
            catch (Exception ex)
            {
                log?.LogWarning(ex, "[Config] 配置 schema 反序列化失败, 回退默认值");
                break;
            }
        }
        return new SidekickConfig();
    }

    /// <summary>按 JsonException.Path（$.a.b）把坏字段重置为 schema 默认值；数组/复杂路径放弃修复。</summary>
    private bool TryRepairBadPath(JsonNode? root, string? jsonPath)
    {
        if (root is null || ParseJsonPath(jsonPath) is not { } segments) return false;
        var node = root;
        for (var i = 0; i < segments.Length - 1; i++)
        {
            if (node is not JsonObject obj || obj[segments[i]] is not JsonObject next) return false;
            node = next;
        }
        if (node is not JsonObject target) return false;
        if (TryGetDefaultValue(segments, out var fallback)) target[segments[^1]] = fallback?.DeepClone();
        else target.Remove(segments[^1]);
        return true;
    }

    private static string[]? ParseJsonPath(string? jsonPath)
    {
        if (string.IsNullOrEmpty(jsonPath) || jsonPath[0] != '$') return null;
        var trimmed = jsonPath.TrimStart('$', '.');
        if (trimmed.Length == 0) return null;
        var segments = trimmed.Split('.');
        return segments.Any(s => s.Length == 0 || s.Contains('[')) ? null : segments;
    }

    /// <summary>取默认 schema 的节点值 (可能是 JSON null)。</summary>
    private bool TryGetDefaultValue(string[] segments, out JsonNode? value)
    {
        JsonNode? cursor = DefaultRoot();
        foreach (var segment in segments)
        {
            if (cursor is not JsonObject obj || !obj.TryGetPropertyValue(segment, out cursor))
            {
                value = null;
                return false;
            }
        }
        value = cursor;
        return true;
    }

    private JsonObject DefaultRoot()
    {
        _defaultRoot ??= JsonSerializer.SerializeToNode(
            CreateDefault(), ConfigJsonContext.Default.SidekickConfig) as JsonObject ?? new JsonObject();
        return _defaultRoot;
    }

    /// <summary>读文件兜底: IO 异常返回 null (同步盘占用/权限/损坏)。</summary>
    private static string? TryReadFile(string path)
    {
        try { return File.ReadAllText(path); }
        catch { return null; }
    }

    private void RefreshTypedNoLock()
    {
        // schema 反序列化兜底: JSON 合法但类型不符 (手工编辑/互认文件写坏) 不允许
        // 崩出 Load() —— 那是启动即死; 坏字段逐个重置为 schema 默认, 其余配置保留。
        var typed = DeserializeTolerant();
        // 路径变量展开与钳制 (与 config.ts 加载尾段一致)
        typed = typed with
        {
            // 键被移除/显式 null 时反序列化可能得到 null，回落到 schema 默认值，
            // 否则 ExpandPath(null) 会 NRE（配置导出→导入闭环必踩）。
            Capture = typed.Capture with { Dir = ExpandPath(typed.Capture.Dir ?? "{Pictures}/Sidekick") },
            Recorder = typed.Recorder with { Dir = ExpandPath(typed.Recorder.Dir ?? "{Videos}/Sidekick") },
            Appearance = AppearanceNormalize.Clamp(typed.Appearance),
            FloatBall = FloatBallNormalize.Clamp(typed.FloatBall),
            Display = DisplayNormalize.Clamp(typed.Display),
        };
        _current = typed;
    }

    /// <summary>用户配置备份路径（借鉴 Flow.Launcher JsonStorage 的 .bak 机制）。</summary>
    private string BackupPath => paths.UserConfigPath + ".bak";

    /// <summary>
    /// 从 .bak 恢复用户配置。备份也损坏/不存在时返回 false，调用方回落到默认值。
    /// </summary>
    private bool TryLoadUserBackupNoLock(out JsonObject backup)
    {
        backup = new JsonObject();
        var text = TryReadFile(BackupPath);
        if (text is null) return false;
        if (!TryParseNode(text, out var node) || node is not JsonObject obj) return false;
        backup = obj;
        return true;
    }

    private bool SaveUserConfigNoLock() => SaveRootNoLock(_root);

    /// <summary>A1: 写入指定快照（后台线程与同步路径共用；快照与 _root 解耦避免并发改树）。</summary>
    private bool SaveRootNoLock(JsonNode root)
    {
        lock (_writeGate) return SaveRootCore(root);
    }

    private bool SaveRootCore(JsonNode root)
    {
        try
        {
            var dir = Path.GetDirectoryName(paths.UserConfigPath);
            if (dir is not null) Directory.CreateDirectory(dir);
            var tmp = paths.UserConfigPath + ".tmp";
            var json = root.ToJsonString(ConfigJsonContext.Default.Options);
            // P2-D: WriteAllText 不保证落盘；先 flush 到磁盘再 rename，
            // 否则断电后可能出现"新文件内容被截断"（.bak 只能救回上一版）。
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(fs))
            {
                writer.Write(json);
                writer.Flush();
                fs.Flush(flushToDisk: true);
            }

            // 借鉴 Flow.Launcher: 覆盖前留一份 .bak，主文件损坏时可回滚。
            // 只在主文件已存在且有效时备份，避免把损坏内容固化成"备份"。
            // 写放大已由 ApplyMany 收敛为"每次保存一次写盘", 这里保持每写一备
            // (单次拷贝 ~20KB, 代价可忽略), 换取同日崩溃也能恢复到上一次保存。
            if (File.Exists(paths.UserConfigPath) &&
                TryReadFile(paths.UserConfigPath) is { } previous &&
                TryParseNode(previous, out _))
            {
                File.Copy(paths.UserConfigPath, BackupPath, overwrite: true);
            }
            File.Move(tmp, paths.UserConfigPath, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            log?.LogError(ex, "[Config] 落盘失败: {Path}", paths.UserConfigPath);
            return false;
        }
    }

    // ---- A1: 异步落盘队列（单消费者 + 防抖合并）----

    private void QueuePersistNoLock()
    {
        var snapshot = _root.DeepClone();
        lock (_persistGate)
        {
            _pendingRoot = snapshot;
            _persistTimer ??= new Timer(_ => PersistTick(), null, Timeout.Infinite, Timeout.Infinite);
            _persistTimer.Change(_asyncPersistDelayMs, Timeout.Infinite);
        }
    }

    private void PersistTick()
    {
        JsonNode? snapshot;
        lock (_persistGate)
        {
            snapshot = _pendingRoot;
            _pendingRoot = null;
        }
        if (snapshot is null) return;

        SaveRootNoLock(snapshot);

        // 写盘期间又有新改动 → 继续排队，保证最后状态一定落盘
        lock (_persistGate)
        {
            if (_pendingRoot is not null) _persistTimer?.Change(_asyncPersistDelayMs, Timeout.Infinite);
        }
    }

    /// <summary>进程退出/测试用：立即把待写快照落盘。</summary>
    public void FlushPending()
    {
        JsonNode? snapshot;
        lock (_persistGate)
        {
            _persistTimer?.Change(Timeout.Infinite, Timeout.Infinite);
            snapshot = _pendingRoot;
            _pendingRoot = null;
        }
        if (snapshot is not null) SaveRootNoLock(snapshot);
    }

    public void Dispose()
    {
        FlushPending();
        lock (_persistGate)
        {
            _persistTimer?.Dispose();
            _persistTimer = null;
        }
    }

    private bool IsKnownKey(string dotPath)
    {
        _knownKeys ??= CollectSchemaPaths(DefaultRoot());
        return _knownKeys.Contains(dotPath);
    }

    /// <summary>枚举默认 schema 的全部点分路径 (对象与数组节点都算已知键)。</summary>
    private static HashSet<string> CollectSchemaPaths(JsonNode? root)
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Walk(root, "");
        return keys;

        void Walk(JsonNode? node, string prefix)
        {
            if (node is not JsonObject obj) return;
            foreach (var (name, child) in obj)
            {
                var path = prefix.Length == 0 ? name : prefix + "." + name;
                keys.Add(path);
                Walk(child, path);
            }
        }
    }

    private static void DeepMerge(JsonObject target, JsonObject overlay)
    {
        foreach (var (key, overlayVal) in overlay)
        {
            // config.ts 语义: undefined/null 覆盖值跳过, 保留基线
            if (overlayVal is null) continue;
            if (overlayVal is JsonObject overlayObj)
            {
                if (target[key] is JsonObject targetObj) DeepMerge(targetObj, overlayObj);
                else target[key] = overlayObj.DeepClone();
            }
            else
            {
                target[key] = overlayVal.DeepClone(); // 数组/标量整体替换
            }
        }
    }

    private static bool TryParseNode(string json, out JsonNode? node)
    {
        try { node = JsonNode.Parse(json); return node is not null; }
        catch (JsonException) { node = null; return false; }
    }

    private static SidekickConfig CreateDefault() => new()
    {
        Links =
        [
            new LinkItem { Id = "l1", Name = "国家中小学智慧教育平台", Url = "https://www.zxx.edu.cn", Enabled = true },
            new LinkItem { Id = "l2", Name = "希沃白板", Url = "https://easinote.seewo.com", Enabled = true },
            new LinkItem { Id = "l3", Name = "学科网", Url = "https://www.zxxk.com", Enabled = true },
            new LinkItem { Id = "l4", Name = "百度文库", Url = "https://wenku.baidu.com", Enabled = false },
            new LinkItem { Id = "l5", Name = "中国知网", Url = "https://www.cnki.net", Enabled = false },
        ],
    };

    private static string ExpandPath(string? p) => (p ?? string.Empty)
        .Replace("{Pictures}", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures))
        .Replace("{Videos}", Environment.GetFolderPath(Environment.SpecialFolder.MyVideos))
        .Replace("{Home}", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
}
