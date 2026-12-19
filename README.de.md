# Ensign

[English](README.md) | [Türkçe](README.tr.md) | **Deutsch**

Ein von Subnautica inspirierter Windows-Desktop-Assistent, der Systemereignisse (Start, Internetverbindung, Bildschirmsperre, Herunterfahren, Akku- und Ladezustand) erkennt und mit KI-Sprachausgaben meldet.

---

## Funktionen

- **System- & Netzwerküberwachung:** Internetprüfung beim Start, schnelle parallele Ping- & System-Netzwerkerkennung für sofortige Online-/Offline-Meldungen, Bildschirmsperre (`Win+L` & automatische Sperre) sowie Abschiedston beim Herunterfahren.
- **Strom- & Akku-Benachrichtigungen:** Meldungen beim Anschließen/Trennen des Ladekabels, vorzeitigem Trennen und einstellbarem Akku-Schwellenwert (`10 % – 95 %`). *(Auf Desktop-PCs ohne Akku werden die Akku-Einstellungen automatisch ausgeblendet.)*
- **DLC-Soundpakete & Vorlagen:** Soundpakete werden extern aus dem Repository [Ensign-Packs](https://github.com/Makroselo/Ensign-Packs) geladen, um die Anwendung schlank zu halten. Das Standardpaket **Cyclops** wird beim ersten Start automatisch installiert; der DLC-Bereich prüft die Dateiintegrität und bietet bei fehlenden Dateien die Option **Erneut laden**.
- **Eigene Sounds (Drag & Drop):** Ziehen Sie `.mp3`-, `.wav`-, `.m4a`- oder `.wma`-Dateien direkt auf ein Ereignisfeld oder klicken Sie zum Auswählen. Über **Ändern** lassen sich eigene Sounds auswählen oder durch Gedrückthalten löschen.
- **Mehrsprachigkeit:** Erkennt beim ersten Start automatisch die Windows-Sprache und ermöglicht im Bereich *Weitere Einstellungen* den direkten Wechsel zwischen **Türkçe**, **English** und **Deutsch**.
- **Leiser System-Tray-Modus:** Läuft unauffällig im Windows-Infobereich und minimiert beim Schließen oder Minimieren dorthin.
- **Einzelinstanz & Auto-Update:** Verhindert doppelte Instanzen (holt das laufende Fenster in den Vordergrund) und prüft automatisch GitHub Releases auf neue Versionen.

---

## Screenshots

| Einstellungen | DLC-Pakete |
| :---: | :---: |
| ![Einstellungen](docs/screenshots/settings.png) | ![DLC-Pakete](docs/screenshots/dlc.png) |

| Sound-Optionen | Eigene Sounds |
| :---: | :---: |
| ![Sound-Optionen](docs/screenshots/voices.jpg) | ![Eigene Sounds](docs/screenshots/add-sound.jpg) |

---

## Download & Installation

Laden Sie die passende Einzeldatei-Version von der [Releases](https://github.com/Makroselo/Ensign/releases/latest)-Seite herunter:

- **`Ensign.exe` (Leichtgewichtige Version):** Empfohlen, wenn [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) bereits installiert ist.
- **`Ensign-Standalone.exe` (Eigenständig):** Läuft direkt ohne zusätzliche Runtime-Installation.

> **Hinweis:** Heruntergeladene Soundpakete und Einstellungen werden unter `%LocalAppData%\Ensign\` gespeichert.

---

## Kompilieren (für Entwickler)

Voraussetzung: **.NET 10 SDK** (Windows)

```powershell
dotnet build Ensign.slnx -c Release
```

## Danksagung

Das UI-Design, das benutzerdefinierte `RButton`-Steuerelement und das dunkle Theme sind von [G-Helper](https://github.com/seerge/g-helper) inspiriert.

## Lizenz

Dieses Projekt steht unter der [MIT-Lizenz](LICENSE.txt).
