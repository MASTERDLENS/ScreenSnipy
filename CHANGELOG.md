# Changelog

Notable MiniSnip changes are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and the project uses [Semantic Versioning](https://semver.org/).

## [1.0.0] - 2026-05-30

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
