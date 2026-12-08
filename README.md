# MiniSnipy

MiniSnipy 是一款 Windows 截图标注工具。A Windows tool for capturing, annotating, and saving screenshots.

## 来源与致谢 / Source and credits

MiniSnipy 借用了 Mirochill 发布的 [MiniSnip v1.0.0](https://github.com/Mirochill/MiniSnip/tree/v1.0.0) 源代码，是在此基础上独立维护的截图标注版。感谢 Mirochill 开源原项目。原版权声明和 [MIT 许可证](LICENSE) 随本项目保留。

MiniSnipy reuses source code from [MiniSnip v1.0.0](https://github.com/Mirochill/MiniSnip/tree/v1.0.0) by Mirochill and is maintained independently as an annotation-focused variant. Thank you, Mirochill, for open-sourcing the original project. The original copyright notice and [MIT license](LICENSE) are retained.

## 使用方法 / Quick start

从本仓库的 Releases 下载并运行 `MiniSnipy.exe`。按 `Alt + W` 框选，松开鼠标即可标注。工具栏提供矩形、椭圆、画笔及黑、红、绿、蓝、黄五种颜色。点击带下载图标的「保存」，即可选择文件夹并保存 PNG。

还可以按 `Ctrl + S` 保存，按 `Ctrl + C` 复制，按 `Ctrl + Z` 撤销最后一笔。
按 `Esc` 取消本次截图。截图留在本机。

Download `MiniSnipy.exe` from this repository's Releases. Press `Alt + W`, select an area, then mark it up with a rectangle, ellipse, or freehand pen. Choose black, red, green, blue, or yellow. Use the save button or `Ctrl + S` to choose a folder and save a PNG.

## Features

- Press `Alt + W` to open the capture overlay.
- Drag to select a rectangular region for annotation.
- Hold `Shift` while dragging to constrain the selection to a square `1:1`
  ratio.
- Hover a visible window to display a subtle orange outline.
- Click a highlighted window to annotate its exact bounds.
- Press `Esc` to close the overlay without changing the clipboard.
- Run one instance at a time.
- Keep Win32 window coordinates aligned with screenshot pixels through DPI
  awareness.

The portable executable is unsigned. Windows may show a SmartScreen prompt when it is first launched.

## Usage

| Action | Result |
| --- | --- |
| `Alt + W` | Open the capture overlay |
| Drag | Select a rectangular region for annotation |
| `Shift` + drag | Select a square `1:1` region |
| Hover a window | Highlight the detected window |
| Click a highlighted window | Select the complete window |
| `Ctrl + S` | Choose where to save the annotated PNG |
| `Ctrl + C` | Copy the annotated capture to the clipboard |
| `Esc` | Close the overlay without touching the clipboard |

## Requirements

- Windows 10 or Windows 11.
- Windows PowerShell 5.1 or PowerShell 7.
- .NET Framework 4.x with
  `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`.
- No additional SDK, NuGet package, or third-party dependency.

## Build and Test

MiniSnipy uses the .NET Framework compiler already available on
Windows. The project stays easy to audit and quick to build:

```powershell
.\build.ps1
.\test.ps1
```

The default build writes the Chinese `build/MiniSnipy.exe`. To build, verify, and install that edition for the current user, run `.\install.ps1`.

Run `.\build.ps1 -English` to build `build/MiniSnipy-English.exe` and `.\test.ps1 -English` to test it. Close the other edition before switching, since both editions use `Alt + W` and share the single-instance lock.

The test script compiles a temporary executable, runs the checks, and removes
the temporary artifact. The current suite covers:

- rectangular selection normalization;
- square `Shift 1:1` selection and screen boundaries;
- topmost visible window priority;
- the absence of a target outside detected windows;
- overlay construction on the current desktop.

GitHub Actions runs `build.ps1` and `test.ps1` on `windows-latest`.

## Design

MiniSnipy avoids an active monitoring loop. Windows notifies the application
when `Alt + W` is pressed. Visible windows are enumerated and the desktop image
is copied only when the overlay opens.

During interaction, MiniSnipy invalidates only the regions that visually
change. The opaque screenshot buffer uses a 24-bit RGB format, and reusable
graphics resources stay cached for the lifetime of the overlay.

The measurement method and before-and-after results are documented in
[docs/PERFORMANCE.md](docs/PERFORMANCE.md).

```mermaid
sequenceDiagram
    participant U as User
    participant W as Windows
    participant M as MiniSnipy

    U->>W: Alt + W
    W->>M: WM_HOTKEY
    M->>M: Capture desktop and detect windows
    M-->>U: Display overlay
    U->>M: Click or drag
    M-->>U: Show annotation toolbar
    U->>M: Annotate and save or copy
    M-->>U: Close overlay
```

## Repository Layout

| Path | Purpose |
| --- | --- |
| `src/` | WinForms source code and Win32 interop |
| `tests/` | Self-contained tests without third-party dependencies |
| `build.ps1` | Compile `MiniSnipy.exe` and embed the MIT license |
| `test.ps1` | Test compilation and execution |
| `install.ps1` | Local build, verification, installation, and startup |
| `app.manifest` | Windows compatibility and `asInvoker` privilege level |

## Contributing

Focused fixes and measurable improvements are welcome. Read
[CONTRIBUTING.md](CONTRIBUTING.md) before opening a pull request. All
participation in this project must follow the
[Code of Conduct](CODE_OF_CONDUCT.md).

To report a vulnerability, follow [SECURITY.md](SECURITY.md) instead of
opening a public issue.

## License

MiniSnipy is available under the [MIT License](LICENSE).
