# Ensign

**English** | [Türkçe](README.tr.md) | [Deutsch](README.de.md)

A Subnautica-themed Windows desktop assistant that monitors system events (startup, internet connectivity, screen lock, shutdown, battery, and power state) and announces them using AI voice lines.

---

## Features

- **System & Network Monitoring:** Startup internet check, fast parallel ping + OS network event detection for instant online/offline alerts, screen lock (`Win+L` and auto-lock), and farewell audio on system/session shutdown.
- **Power & Battery Alerts:** Charger plug/unplug notifications, early unplug alerts, and a configurable low-battery threshold (`10% – 95%`). *(Battery settings are automatically hidden on desktop PCs without a battery.)*
- **DLC Sound Packs & Presets:** Sound packs are downloaded externally from [Ensign-Packs](https://github.com/Makroselo/Ensign-Packs) to keep the executable lightweight. The default **Cyclops** pack is installed automatically on first launch, and the DLC screen verifies file integrity with a **Re-download** option if any pack files are missing.
- **Custom Sounds (Drag & Drop):** Drag and drop `.mp3`, `.wav`, `.m4a`, or `.wma` files directly onto any event slot, or click to browse. Use **Edit** per event to switch between custom sounds or hold-to-delete them.
- **Multi-Language Support:** Automatically detects your Windows language on first launch and supports instant switching between **Türkçe**, **English**, and **Deutsch** in the extra settings panel.
- **Silent System Tray Mode:** Runs quietly in the Windows system tray and minimizes to the tray when closed or minimized.
- **Single Instance & Auto-Updater:** Prevents duplicate instances (brings the existing window to front) and checks GitHub Releases for updates automatically.

---

## Screenshots

| Settings | DLC Packs |
| :---: | :---: |
| ![Settings](docs/screenshots/settings.png) | ![DLC Packs](docs/screenshots/dlc.png) |

| Voice Preferences | Add Custom Sound |
| :---: | :---: |
| ![Voice Preferences](docs/screenshots/voices.jpg) | ![Add Sound](docs/screenshots/add-sound.jpg) |

---

## Download & Installation

Download the single-file build that fits your system from the [Releases](https://github.com/Makroselo/Ensign/releases/latest) page:

- **`Ensign.exe` (Lightweight):** Recommended if [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) is already installed.
- **`Ensign-Standalone.exe` (Self-Contained):** Runs out of the box with no runtime installation required.

> **Note:** Downloaded sound packs and settings are stored in `%LocalAppData%\Ensign\`.

---

## Building from Source

Requirement: **.NET 10 SDK** (Windows)

```powershell
dotnet build Ensign.slnx -c Release
```

## Acknowledgements

The UI design, custom `RButton` control style, and dark theme approach are inspired by [G-Helper](https://github.com/seerge/g-helper).

## License

This project is licensed under the [MIT License](LICENSE.txt).
