# Vitra 3.0.0 • Midnight Forest

[Português](README.md) · [Windows x64 releases](https://github.com/Mar-ce-lo01/Vitra/releases)

Vitra is a native Windows 11 music and video library. Download authorized media, build playlists and pick up an offline video where you stopped. The interface is in Brazilian Portuguese.

![Midnight Forest](SoundFlow/Assets/MidnightForest.png)

## Installation

1. Download **Vitra-Setup-x64.exe** from [the latest stable release](https://github.com/Mar-ce-lo01/Vitra/releases/latest/download/Vitra-Setup-x64.exe). For offline installation, choose [Vitra-Setup-Offline-x64.exe](https://github.com/Mar-ce-lo01/Vitra/releases/download/v3.0.0/Vitra-Setup-Offline-x64.exe) instead. Close any running copy of Vitra or SoundFlow.
2. Choose **Instalar** or **Atualizar**. The public installer needs internet access to fetch about 143 MB of pinned third-party tools. It checks SHA-256 before installation. The installer is unsigned.
3. Use the first-run guide or **Início** to choose separate audio and video folders. Playback works offline on standard Windows 11. N editions may need Microsoft's media components.

Upgrade from 2.0 using the installer once. Existing profiles skip the guide. Future compatible updates can be installed from **Configurações**. Automatic updates are off by default. Rollback requires a compatible backup from an in-app update. Installing 3.0.0 over 2.0 does not create a permanent 2.0 rollback point.

The button next to volume toggles the synchronized **Em reprodução** panel. New profiles open it on first playback. Vitra remembers your choice.

Vitra keeps the existing SoundFlow profile and SQLite database. Exit Vitra from the tray before uninstalling. By default the uninstaller keeps your media and settings and removes the program and recognized recovery copies. Erasing the profile also removes playlists, history, private tools and caches and brings back the first-run guide. Media deletion requires a separate selection and confirmation. Review every path, including any original files. Deletion is permanent and bypasses the Recycle Bin.

## Using Vitra

- Paste an HTTP or HTTPS link in **Início**. Choose a single item or a playlist, format, quality and destination. Select **Baixar**, review the preview and confirm with **Adicionar à fila**.
- MP3 defaults to 320 kbps. MP4 defaults to 1080p with preferences up to 2160p or best available. Source quality and support vary. A higher encoding rate cannot restore missing audio detail.
- Manage up to four concurrent transfers under **Downloads**. Resume support depends on the source.
- Search **Músicas**, import local tracks and create playlists. **Vídeos** supports favorites, watch progress, SRT and WebVTT. Use Space to pause, F for full screen, Esc to return, arrows to seek or adjust volume, and M to mute.

Use only media you own or have permission to download. No credentials or DRM bypass are required or provided.

## Build and contribute

From 64-bit PowerShell on Windows 11, run `./build.ps1` and then `./packaging/Public.ps1` for the release installer. For local integration tests, run `./packaging/PrepareTools.ps1`, `./tests/Run.ps1` and `./tests/Run.ps1 -Transport`. The optional `-Online` test downloads licensed samples. See [test coverage and limitations](TESTES.md).

The existing SoundFlow project uses C#, WPF, MVVM, .NET Framework 4.8, Windows SQLite and native media controls. Fork the repository and open a pull request against `main`. Include test results and exclude personal media, local paths and credentials.

Vitra code is available under the [MIT License](LICENSE). [yt-dlp](https://github.com/yt-dlp/yt-dlp#licensing) and [FFmpeg](https://ffmpeg.org/legal.html) run as separate tools and retain their own [licenses](LICENCAS.md).
