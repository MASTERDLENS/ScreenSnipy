# SCREENSNIPY

**最轻量化的集成式截图工具。**

**The lightest all-in-one screenshot tool.**

![ScreenSnipy Logo](docs/assets/screensnipy-social.png)

[![下载简体中文版](https://img.shields.io/badge/Download-简体中文版-1769d2?style=for-the-badge)](https://github.com/MASTERDLENS/MiniSnipy/releases/download/screensnipy-v1.0.3/SCREENSNIPY-v1.0.3-windows-x64-zh.zip) [![Download English](https://img.shields.io/badge/Download-English-253851?style=for-the-badge)](https://github.com/MASTERDLENS/MiniSnipy/releases/download/screensnipy-v1.0.3/SCREENSNIPY-v1.0.3-windows-x64-en.zip)

![15 秒演示：框选报错区域、画箭头并提取文字](docs/assets/screensnipy-demo.gif)

*15 秒演示。报错页面为示例，提取文字卡片展示实际 OCR 结果。*

SCREENSNIPY 是一款 Windows 截图标注和有声录屏工具。按 `Alt + W` 框选，从同一个工具栏标注并保存截图，或选择音源录制 MP4。

SCREENSNIPY is a Windows tool for screenshot annotation and screen recording with audio. Press `Alt + W` to select an area, then annotate and save a screenshot or choose an audio source and record an MP4.

## 下载 / Downloads

- [简体中文版](https://github.com/MASTERDLENS/MiniSnipy/releases/download/screensnipy-v1.0.3/SCREENSNIPY-v1.0.3-windows-x64-zh.zip) · 解压整个 ZIP 后运行 `SCREENSNIPY.exe`。
- [English edition](https://github.com/MASTERDLENS/MiniSnipy/releases/download/screensnipy-v1.0.3/SCREENSNIPY-v1.0.3-windows-x64-en.zip) · Extract the entire ZIP, then run `SCREENSNIPY-English.exe`.

程序启动后，SCREENSNIPY 图标会出现在 Windows 通知区域，包括任务栏箭头展开的隐藏图标区。右击图标可调整截图或录屏快捷键、选择默认保存目录、设置开机启动或退出。切换语言版本前，请从托盘退出正在运行的版本。

When SCREENSNIPY starts, its icon appears in the Windows notification area, which includes the hidden icons menu beside the clock. Right-click it to edit either shortcut, set the default save folder, toggle startup at sign-in or exit. Exit the running edition before switching languages.

## 使用 / Usage

| 操作 / Action | 功能 / Result |
| --- | --- |
| `Alt + W` 或双击托盘图标 / Double-click the tray icon | 打开截图框选 / Open screenshot selection |
| `Alt + Shift + W` | 打开录屏框选，框选后显示音源菜单 / Open recording selection and show the audio menu after selection |
| 拖动、按住 `Shift` 拖动或单击高亮窗口 / Drag, Shift-drag or click a highlighted window | 选择区域、正方形或窗口 / Select an area, square or window |
| 矩形、椭圆、画笔 / Rectangle, Ellipse, Pen | 标注截图 / Annotate the screenshot |
| 线条 / Lines | 选择箭头、直线或曲线。画曲线时，拖出两端后移动鼠标，单击确定弯曲位置 / Choose Arrow, Straight line or Curve. For a curve, drag between its ends, move to bend it, then click to confirm |
| 粗细 / Width | 选择 1、3、6 px 或输入 1–30 px / Choose 1, 3 or 6 px, or enter 1–30 px |
| 移动和旋转 / Move and rotate | 拖动已有标注可移动。选中后拖动旋转手柄可旋转 / Drag an existing mark to move it. Select it and drag the rotation handle to rotate |
| 文本 / Text | 单击输入，拖边框移动，拖四角改变大小，点框外确认，双击重新编辑。`Enter` 换行，`Ctrl + Enter` 确认，`Esc` 取消编辑 / Click to type, drag the edge to move or a corner to resize, click outside to confirm, and double-click to edit again. Use `Enter` for a new line, `Ctrl + Enter` to confirm or `Esc` to cancel editing |
| 提取文字 / Extract | 识别选区原图中的文字，在结果窗口检查、编辑或复制 / Recognize text in the original selection, then review, edit or copy it in the result window |
| `Ctrl + Z` / `Ctrl + C` / `Ctrl + S` | 撤销标注、复制截图、保存 PNG / Undo a mark, copy the screenshot or save a PNG |
| 录屏 / Record | 选择电脑声音、麦克风、两者或无音频，选定保存路径后开始录制 / Choose system audio, microphone, both or video only, and choose a path to start recording |
| 停止并保存 / Stop and save | 结束录制并保存 MP4 / Finish and save an MP4 |
| `Esc` | 关闭截图选择界面 / Close the capture overlay |

录屏框选范围须在同一台显示器内。录制时会保留选区边框，框内页面可以继续操作。按截图或录屏快捷键可回到停止面板。静音也会正常保存 MP4。选择「无音频」时，MP4 只包含画面。

Choose an area on one display. The recording outline stays visible while you work inside it. Press either shortcut to focus the controls. Recordings still save when the selected source is silent. Choose **None (video only)** to omit the audio track.

文字提取在本机处理，使用 Windows 已安装的文字识别语言。Text extraction runs locally and uses the OCR languages installed in Windows.

## 卸载 / Uninstall

先从托盘退出 SCREENSNIPY，再运行同一目录下的 `Uninstall.exe`，核对目录后确认。截图和录屏文件会保留。

Exit SCREENSNIPY from the tray, run `Uninstall.exe` in the same folder, and confirm the folder. Your screenshots and recordings are preserved.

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
