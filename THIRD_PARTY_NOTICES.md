# Third-party development tools

No third-party executable is committed to this repository. `eng/provision-tools.ps1` downloads pinned development artifacts into the Git-ignored `.tools/` directory and verifies their SHA-256 hashes against `eng/tool-versions.json`.

## yt-dlp

- Version: 2026.11.23
- Source and release: <https://github.com/yt-dlp/yt-dlp/releases/tag/2026.11.23>
- Selected artifact: `yt-dlp.exe`
- SHA-256: `622ed48023cac1daa52a3bf3a6ac38f03514de214b5f0fa069389fd0f6d17e5c`
- License note: the repository source is primarily Unlicense, while the PyInstaller Windows executable combines components under additional licenses and is distributed under GPL-compatible obligations. The executable exposes its compiled license information through `yt-dlp.exe --license`.

## FFmpeg

- Build version: `n9.1-10-g918444b930`
- Build release: <https://github.com/FFmpeg-Builds/FFmpeg-Builds/releases/tag/autobuild-2026-12-04-12-45>
- Selected artifact: `ffmpeg-n9.1-10-g918444b930-win64-lgpl-9.1.zip`
- SHA-256: `888152c46c2512167b1db36ba21a8cbcfcbec38e66a656d43b5b45aee810082f`
- License note: the selected archive is the static Windows x64 LGPL variant. Retain the license, source information, and notices included in the archive. FFmpeg licensing guidance is available at <https://ffmpeg.org/legal.html>.

These selections cover Windows development only. The future Linux container must pin and audit its own architecture-specific artifacts before distribution.
