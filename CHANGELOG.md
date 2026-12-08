# Changelog

Notable SCREENSNIPY changes and the MiniSnipy and MiniSnip release history are documented here.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and the project uses [Semantic Versioning](https://semver.org/).

## ScreenSnipy 1.0.3

- Refine the annotation rotation handle and pointer with a bent arrow and corner mark.

## ScreenSnipy 1.0.2

- Rotate selected annotations with a rotation handle and distinct pointer cues.
- Set annotation stroke width with three presets or a custom value.

## ScreenSnipy 1.0.1

- Drag existing screenshot annotations to reposition them. Undo restores the previous position.

## ScreenSnipy 1.0

- Public release with screenshots, annotations, offline OCR, screen recording, configurable tray shortcuts, and an uninstaller.

## Internal development 2.0.4

- Add offline text extraction from the selected screenshot area, with a review and copy dialog.

## 2.0.3

- Use the new logo for executable files and the Windows notification area.
- Add separate configurable screenshot and recording shortcuts, a default save folder, and optional Windows startup to the tray menu.
- Include a localized uninstaller in each package.

## 2.0.2

- Add a Lines menu with arrows, straight lines and curves for screenshot annotations.
- Add a separate Text tool for multiline annotations, with undo, copy and PNG export.

## 2.0.1

- Save recordings even when the selected audio source stays silent, and add a video-only audio option.
- Keep an outline around the selected live screen region while recording.

## 2.0.0

- Release as SCREENSNIPY with separate Simplified Chinese and English packages.
- Add region recording with system audio, microphone audio, or both, powered by ScreenRecorderLib 7.0.1.
- Add recording controls and a tray menu to the existing screenshot and annotation workflow.

## 1.1.0

- Keep the selected area open for editing after capture.
- Annotate with rectangles, ellipses, or a freehand pen in five colors.
- Undo a mark, copy the annotated image, or choose a destination for PNG export.
- Report a shortcut conflict instead of silently exiting.

## [1.0.0] - 2026-05-30 (upstream MiniSnip)

### Added

- Rectangular region capture to the clipboard with `Alt + W`.
- Square `1:1` mode while holding `Shift`.
- Visible window detection and one-click window capture.
- Compact overlay with a window outline, label, and selection dimensions.
- DPI awareness and single-instance execution.
- PowerShell build, test, and local installation scripts.
- Automated tests and GitHub Actions continuous integration.
- English interface, documentation, and repository metadata.
- Vivid README hero artwork.

### Optimized

- Invalidation limited to visually modified regions during interaction.
- Reuse of overlay-related GDI+ resources.
- Opaque screenshot buffer stored in 24-bit RGB format.

[1.0.0]: https://github.com/Mirochill/MiniSnip/releases/tag/v1.0.0
