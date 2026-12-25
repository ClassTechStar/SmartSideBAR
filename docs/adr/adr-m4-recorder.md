# ADR-M4：录屏走 Windows.Graphics.Capture + MediaFoundation 最小闭环

- 状态：已定（已落代码）
- 相关代码：`src/SmartSideBAR.Windows/Recording/GraphicsCaptureRecorder.cs`、`src/SmartSideBAR.Avalonia/WindowRouter.cs`、`SidekickConfig.RecorderConfig`

## 背景

课堂录屏只是「讲完一节课能回看」的附属能力，不是视频工作站。此前评估过两条更容易失控的路：
自研 D3D 编码管线（维护成本高），以及外挂 ffmpeg（安装包体积与杀软误报）。
Electron 版用的是系统能力，Avalonia 版要保持同一水平：开箱即录，不引第三方二进制。

## 决定

管线固定为一条最小闭环，全程使用 WinRT 投影，不手写 COM vtable：

```
GraphicsCaptureItem
  → Direct3D11CaptureFramePool（GPU 纹理零拷贝）
  → MediaStreamSource
  → MediaTranscoder（系统 H.264 编码器）
  → MP4
```

- 参数只暴露 `recorder.fps` 与 `recorder.bitrate`；码率下限 500 kbps，避免写坏文件。
- 能力探测走 `GraphicsCaptureSession.IsSupported()`（需 Win10 1803+），不支持时由调用方提示而不是抛到 UI。
- 麦克风混流**不在本轮范围**：`RecorderOptions.Microphone` 只作为契约保留，
  开启时记录一条「麦克风混流尚未实现」的警告，不假装录到了声音。
- 暂停/继续按「不落帧 + 成片时间线跳过暂停段」实现，不留空洞。

## 代价

1. **机型风险**：部分机器（例如骁龙 ARM 上跑 x64 仿真）的 MediaFoundation 管道会在转码准备阶段
   直接把进程带崩，且没有托管异常可捕获。因此保留 `recorder.enabled` 总开关作为自保手段，
   并写进配置注释——关掉比崩溃好。
2. **只有画面**：`recorder.mic` 目前不产生音频轨；设置页对该项只读展示，不提供可配置假象。
3. **依赖系统编码器**：目标机器缺少 H.264 编码器时只能失败，不自带软编兜底。

## 变更记录

- 2026-12：随第三轮优化落地暂停/继续与净时长统计；麦克风混流仍未实现（保持只读展示）。
