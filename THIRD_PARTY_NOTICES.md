# 第三方组件清单（SPDX）

> 本文件列出 SmartSideBAR 直接依赖的第三方组件、许可证与用途。
> 格式借鉴 Inkeys 的第三方表：组件 / 版本 / 许可证(SPDX) / 用途 / 备注。
> **只写公开可核实的事实**：SPDX 标识取自各项目公开的许可证声明；「本项目未修改其源码」如实记录。
> 间接依赖（NuGet 传递依赖）不在此表逐条列出，以锁定文件与许可证文件为准。

| 组件 | 版本 | 许可证 (SPDX) | 用途 | 备注 |
|---|---|---|---|---|
| Avalonia | 11.3.20 | MIT | UI 框架（窗口 / 面板 / 布局 / 输入） | 本项目未修改其源码 |
| Avalonia.Themes.Fluent | 11.3.20 | MIT | Fluent 主题资源 | 本项目未修改其源码 |
| Avalonia.Svg.Skia | 11.3.0 | MIT | SVG 图标渲染（rail 图标） | 本项目未修改其源码 |
| Avalonia.Skia | 11.3.20 | MIT | Skia 渲染后端（headless 测试用） | 仅测试引用 |
| Avalonia.Headless | 11.3.20 | MIT | 无头 UI 测试宿主 | 仅测试引用 |
| Avalonia.Headless.XUnit | 11.3.20 | MIT | xUnit 集成（AvaloniaFact） | 仅测试引用 |
| Microsoft.Extensions.DependencyInjection | 10.0.0 | MIT | 服务容器（Program.cs 装配） | 本项目未修改其源码 |
| Microsoft.Extensions.Logging | 10.0.0 | MIT | 日志抽象 | — |
| Microsoft.Extensions.Logging.Abstractions | 10.0.0 | MIT | 日志抽象（Windows / Core 层） | — |
| System.Management | 10.0.0 | MIT | WMI（USB / 打印机轮询） | 整程序集保留，避免裁剪失效 |
| System.Drawing.Common | 10.0.0 | MIT | GDI+ 截图与图像编码 | 仅 Windows 层使用 |
| Microsoft.NET.Test.Sdk | 17.14.1 | MIT | 测试宿主 | 仅测试引用 |
| xunit | 2.9.3 | Apache-2.0 | 单元测试框架 | 仅测试引用 |
| xunit.runner.visualstudio | 3.1.0 | Apache-2.0 | xUnit 与 VSTest 集成 | 仅测试引用 |
| coverlet.collector | 6.0.4 | MIT | 覆盖率采集 | 仅测试引用 |

## 关于笔迹平滑与预测

方案 §6.2 提到「借 Inkeys 采用的 Google ink-stroke-modeler」。本项目**没有复制该项目的代码**，
而是**自研**了等价的托管实现（`src/SmartSideBAR.Core/Ink/StrokeModeler.cs`：
输入过滤 → 弧长重参数化 → α-β 滤波平滑 → 预测），思路通用但实现独立，
因此不构成衍生作品，也无需登记 NOTICE。

## 第三方素材

| 素材 | 许可证 | 用途 |
|---|---|---|
| MiSans 字体（`src/SmartSideBAR.Avalonia/Assets/Fonts/`） | 见随附字体许可文件 | 全局界面字体 |
| 界面图标（`Assets/icons/`、`Assets/icons-white/`） | 本项目自有 | rail 与工具条图标 |
