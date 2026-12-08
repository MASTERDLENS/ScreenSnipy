# SCREENSNIPY

SCREENSNIPY 是一款 Windows 截图标注和有声录屏工具。按 `Alt + W` 框选，从同一个工具栏标注并保存截图，或选择音源录制 MP4。

SCREENSNIPY is a Windows tool for screenshot annotation and screen recording with audio. Press `Alt + W` to select an area, then annotate and save a screenshot or choose an audio source and record an MP4.

## 下载 / Downloads

- [简体中文版](https://github.com/MASTERDLENS/MiniSnipy/releases/tag/screensnipy-v2.0.0-zh) · 解压整个 ZIP 后运行 `SCREENSNIPY.exe`。
- [English edition](https://github.com/MASTERDLENS/MiniSnipy/releases/tag/screensnipy-v2.0.0-en) · Extract the entire ZIP, then run `SCREENSNIPY-English.exe`.

两个版本共用 `Alt + W`。切换版本前，在托盘菜单选择「退出」。Windows 文件对话框使用系统语言。

Both editions use `Alt + W`. To switch editions, first select **Exit** in the tray menu. Windows file dialogs follow the system language.

## 使用 / Usage

| 操作 / Action | 功能 / Result |
| --- | --- |
| `Alt + W` 或双击托盘图标 / Double-click the tray icon | 打开框选 / Open the capture overlay |
| 拖动、按住 `Shift` 拖动或单击高亮窗口 / Drag, Shift-drag or click a highlighted window | 选择区域、正方形或窗口 / Select an area, square or window |
| 矩形、椭圆、画笔 / Rectangle, Ellipse, Pen | 标注截图 / Annotate the screenshot |
| 线条 / Lines | 选择箭头、直线或曲线。画曲线时，拖出两端后移动鼠标，单击确定弯曲位置 / Choose Arrow, Straight line or Curve. For a curve, drag between its ends, move to bend it, then click to confirm |
| 文本 / Text | 单击选区输入文字。`Enter` 换行，`Ctrl + Enter` 确认，`Esc` 取消输入 / Click in the selection to type. Use `Enter` for a new line, `Ctrl + Enter` to confirm and `Esc` to cancel |
| `Ctrl + Z` / `Ctrl + C` / `Ctrl + S` | 撤销标注、复制截图、保存 PNG / Undo a mark, copy the screenshot or save a PNG |
| 录屏 / Record | 选择电脑声音、麦克风、两者或无音频，选定保存路径后开始录制 / Choose system audio, microphone, both or video only, and choose a path to start recording |
| 停止并保存 / Stop and save | 结束录制并保存 MP4 / Finish and save an MP4 |
| `Esc` | 关闭截图选择界面 / Close the capture overlay |

录屏框选范围须在同一台显示器内。录制时会保留选区边框，框内页面可以继续操作。按 `Alt + W` 可回到停止面板。静音也会正常保存 MP4。选择「无音频」时，MP4 只包含画面。

Choose an area on one display. The recording outline stays visible while you work inside it. Press `Alt + W` to focus the controls. Recordings still save when the selected source is silent. Choose **None (video only)** to omit the audio track.

## 来源与致谢 / Source and credits

SCREENSNIPY 沿用了 [MiniSnipy](https://github.com/MASTERDLENS/MiniSnipy/releases/tag/v1.1.0) 的截图与标注设计和代码，并借鉴 [ScreenRecorderLib](https://github.com/sskodje/ScreenRecorderLib) 的屏幕录制和音源选择示例，集成其 7.0.1 版录屏库。MiniSnipy 源自 Mirochill 的 [MiniSnip v1.0.0](https://github.com/Mirochill/MiniSnip/releases/tag/v1.0.0)。感谢 MiniSnipy、Mirochill、ScreenRecorderLib 作者及项目贡献者的创意和开源工作。

SCREENSNIPY builds on the screenshot and annotation design and code of [MiniSnipy](https://github.com/MASTERDLENS/MiniSnipy/releases/tag/v1.1.0), which came from Mirochill’s [MiniSnip v1.0.0](https://github.com/Mirochill/MiniSnip/releases/tag/v1.0.0). Its recording workflow draws on the capture and audio examples from [ScreenRecorderLib](https://github.com/sskodje/ScreenRecorderLib) and uses version 7.0.1 of the library. Thank you to the MiniSnipy and MiniSnip authors, the ScreenRecorderLib authors, and all contributors for sharing their ideas and code.

发布包保留 [项目 MIT 许可证](LICENSE)和 ScreenRecorderLib 的 MIT 许可证。 Both MIT licenses are included in the release packages.

## 系统要求 / Requirements

- Windows 10 version 1903 or later, or Windows 11, x64.
- .NET Framework 4.8 and the [Visual C++ x64 Redistributable](https://learn.microsoft.com/cpp/windows/latest-supported-vc-redist).
- Media Foundation. Windows N editions need the Media Feature Pack for recording.
- Keep `ScreenRecorderLib.dll` beside the executable.

## 构建与测试 / Build and test

Use Windows PowerShell 5.1 or PowerShell 7. The build fetches ScreenRecorderLib 7.0.1 from NuGet and checks its SHA-256 before copying the x64 library.

```powershell
.\build.ps1
.\test.ps1
.\build.ps1 -English
.\test.ps1 -English
.\pack.ps1
```

Find both ZIPs in `build/`. Run `.\install.ps1` or `.\install.ps1 -English` to build, check and install an edition locally.

See [the screenshot performance notes](docs/PERFORMANCE.md) for the original overlay design and measurements. See [CONTRIBUTING.md](CONTRIBUTING.md) for contributing and [SECURITY.md](SECURITY.md) for vulnerability reports.
