// ROT (Running Object Table) 查询（Windows 层）。
// 目的：不引 Office Interop 程序集、也不依赖 Marshal.GetActiveObject 的"最后一个实例"语义，
// 而是遍历 ROT 找出所有正在运行的演示软件实例 —— 放映中的那个未必是最后注册的。
// 只读：拿到 COM 对象的 RCW，不做任何写操作。
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace SmartSideBAR.Windows.Office;

/// <summary>按 ProgID 枚举 ROT 中已注册的对象（PowerPoint.Application / KWPP.Application 等）。</summary>
internal static class RunningObjectTable
{
    [DllImport("ole32.dll")]
    private static extern int GetRunningObjectTable(int reserved, out IRunningObjectTable prot);

    [DllImport("ole32.dll")]
    private static extern int CreateBindCtx(int reserved, out IBindCtx ppbc);

    /// <summary>返回匹配 ProgID 的运行实例（可能多个）。失败一律返回空列表，不抛异常。</summary>
    public static IReadOnlyList<object> Enumerate(string progId)
    {
        var result = new List<object>();
        if (string.IsNullOrWhiteSpace(progId)) return result;

        IEnumMoniker? enumerator = null;
        try
        {
            if (CreateBindCtx(0, out var bindCtx) != 0) return result;
            if (GetRunningObjectTable(0, out var rot) != 0) return result;

            rot.EnumRunning(out enumerator);
            enumerator.Reset();
            var monikers = new IMoniker[1];
            // ComTypes 的 IEnumMoniker.Next 第三参是 IntPtr（值传递），计数不会回写，
            // 必须给一块非托管内存让它填。
            var fetched = Marshal.AllocHGlobal(sizeof(int));
            try
            {
                while (enumerator.Next(1, monikers, fetched) == 0)
                {
                    if (Marshal.ReadInt32(fetched) <= 0) break;
                    var moniker = monikers[0];
                    if (moniker is null) continue;
                    try
                    {
                        moniker.GetDisplayName(bindCtx, null, out var displayName);
                        if (string.IsNullOrEmpty(displayName)) continue;
                        if (!displayName.StartsWith(progId, StringComparison.OrdinalIgnoreCase)) continue;
                        rot.GetObject(moniker, out var instance);
                        if (instance is not null) result.Add(instance);
                    }
                    catch (COMException)
                    {
                        // 单个 moniker 失败不影响其余（COM 对象可能已退出）
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(moniker);
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(fetched);
            }
        }
        catch (COMException) { }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
        finally
        {
            if (enumerator is not null) Marshal.ReleaseComObject(enumerator);
        }
        return result;
    }
}
