using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Globalization;

namespace Ensign.Services;

/// <summary>
/// Provides runtime localization for Turkish, English, and German UI strings.
/// </summary>
public static class LocalizationService
{
    public const string Turkish = "tr";
    public const string English = "en";
    public const string German = "de";

    public sealed record LanguageOption(string Code, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }

    public static IReadOnlyList<LanguageOption> SupportedLanguages { get; } =
    [
        new(Turkish, "Türkçe"),
        new(English, "English"),
        new(German, "Deutsch")
    ];

    public static string CurrentLanguage { get; private set; } = DetectSystemLanguage();

    public static string DetectSystemLanguage()
    {
        var iso = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        if (string.Equals(iso, Turkish, StringComparison.OrdinalIgnoreCase))
            return Turkish;
        if (string.Equals(iso, German, StringComparison.OrdinalIgnoreCase))
            return German;
        return English;
    }

    public static string NormalizeLanguage(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return DetectSystemLanguage();

        if (string.Equals(code, Turkish, StringComparison.OrdinalIgnoreCase))
            return Turkish;
        if (string.Equals(code, German, StringComparison.OrdinalIgnoreCase))
            return German;
        if (string.Equals(code, English, StringComparison.OrdinalIgnoreCase))
            return English;

        return DetectSystemLanguage();
    }

    public static void SetLanguage(string? code)
    {
        CurrentLanguage = NormalizeLanguage(code);
    }

    public static string Get(string key)
    {
        var table = CurrentLanguage switch
        {
            Turkish => Tr,
            German => De,
            _ => En
        };

        if (table.TryGetValue(key, out var value))
            return value;

        return En.TryGetValue(key, out var fallback) ? fallback : key;
    }

    public static string Format(string key, params object[] args) =>
        string.Format(CultureInfo.CurrentCulture, Get(key), args);

    private static readonly FrozenDictionary<string, string> Tr = new Dictionary<string, string>
    {
        ["Tab.Settings"] = "Ayarlar",
        ["Tab.Voices"] = "Ses Tercihleri",
        ["Tab.Dlc"] = "DLC Paketleri",

        ["Section.SystemNetwork"] = "Sistem & Bağlantı",
        ["Network.Checking"] = "Ağ: Kontrol ediliyor...",
        ["Network.Online"] = "Ağ: Çevrimiçi",
        ["Network.Offline"] = "Ağ: Çevrimdışı",
        ["Btn.Startup"] = "Açılış",
        ["Btn.NetMonitor"] = "Ağ İzleme",
        ["Btn.ScreenLock"] = "Kilit (Win+L)",
        ["Btn.ScreenLockTooltip"] = "Ekran kilitlendiğinde (Win+L) ses çalar",
        ["Btn.Farewell"] = "Veda",

        ["Section.PowerBattery"] = "Güç & Batarya",
        ["Power.Checking"] = "Güç: Kontrol ediliyor...",
        ["Power.DesktopAc"] = "Güç: Masaüstü (AC)",
        ["Power.AcConnected"] = "Güç: AC Bağlı • %{0}",
        ["Power.Battery"] = "Güç: Pil • %{0}",
        ["Btn.BatteryStartupLow"] = "Düşük Açılış",
        ["Btn.BatteryLow"] = "Pil % Uyarısı",
        ["Btn.PowerCable"] = "Şarj Tak / Çıkar",
        ["Label.BatteryThreshold"] = "Düşük Pil Eşiği",

        ["More.RunAtStartup"] = "Windows Başlangıçta Çalıştır",
        ["More.AutoUpdate"] = "Otomatik Güncelleştir",
        ["More.Language"] = "Dil:",
        ["More.Tooltip"] = "Diğer Ayarlar",
        ["Version.Format"] = "Sürüm: {0}",

        ["Voices.Preset"] = "Hazır Taslak:",
        ["Voices.AddSound"] = "Ses Ekle",
        ["Voices.Folder"] = "Klasör",
        ["Voices.AllPackSounds"] = "Tüm yüklü paketlerden ses seç (Her yer, her yerde)",
        ["Voices.Revert"] = "Geri Al",
        ["Voices.Save"] = "Kaydet",
        ["Voices.Delete"] = "Sil",
        ["Voices.DeleteTooltip"] = "Silmek için basılı tutun (yalnızca kendi eklediğiniz custom sesler)",
        ["Voices.Edit"] = "Düzenle",
        ["Voices.Test"] = "Dene",
        ["Voices.Stop"] = "Durdur",
        ["Voices.Queued"] = "Sırada",
        ["Voices.DropTooltip"] = "Tıklayın veya ses dosyasını (.wav, .mp3, .m4a, .wma) buraya sürükleyip bırakın",
        ["Voices.PickTitle"] = "Bu Olay İçin Ses Seç",
        ["Voices.PickFilter"] = "Ses Dosyaları (*.wav;*.mp3;*.m4a;*.wma)|*.wav;*.mp3;*.m4a;*.wma",
        ["Voices.SoundNotFound"] = "Ses bulunamadı: {0} (Audio\\{1})",

        ["Preset.CyclopsDefault"] = "Cyclops (Varsayılan)",
        ["Preset.Custom"] = "Özel (Custom)",

        ["Group.Basic"] = "Temel",
        ["Group.Battery"] = "Laptop Batarya",
        ["Event.StartupOnline"] = "Açılış (İnternet var)",
        ["Event.StartupOffline"] = "Açılış (İnternet yok)",
        ["Event.NetworkLost"] = "İnternet kopma",
        ["Event.NetworkRestored"] = "İnternet gelme",
        ["Event.ScreenLock"] = "Kilit (Win+L)",
        ["Event.ShutdownFarewell"] = "Veda",
        ["Event.BatteryStartupLow"] = "Düşük batarya açılış",
        ["Event.BatteryLow"] = "Batarya % düşüş",
        ["Event.PowerPlugged"] = "Fişe takılma",
        ["Event.PowerUnpluggedNormal"] = "Fişten ayrılma",
        ["Event.PowerUnpluggedEarly"] = "Erken fişten çekme",

        ["Dlc.HeaderDefault"] = "GitHub ses paketi kataloğu",
        ["Dlc.Refresh"] = "Yenile",
        ["Dlc.Loading"] = "Katalog yükleniyor...",
        ["Dlc.Empty"] = "Katalogda henüz paket bulunamadı.",
        ["Dlc.Listed"] = "{0} ses paketi listelendi",
        ["Dlc.Download"] = "İndir",
        ["Dlc.Redownload"] = "Yeniden İndir",
        ["Dlc.Apply"] = "Uygula",
        ["Dlc.Update"] = "Güncelle",
        ["Dlc.Downloading"] = "{0} indiriliyor... %{1}",
        ["Dlc.Downloaded"] = "{0} indirildi.",
        ["Dlc.DownloadError"] = "İndirme hatası: {0}",
        ["Dlc.FetchError"] = "Katalog alınamadı (çevrimdışı veya repo henüz hazır değil).",

        ["Pack.DownloadingDefault"] = "Cyclops ses paketi indiriliyor...",
        ["Pack.DownloadingDefaultPct"] = "Cyclops ses paketi indiriliyor... %{0}",
        ["Pack.DefaultNotFound"] = "Cyclops paketi bulunamadı (katalog boş).",
        ["Pack.DefaultError"] = "Cyclops paketi indirilemedi (çevrimdışı veya katalog yok).",

        ["Shutdown.BlockingReason"] = "Veda sesi çalınıyor...",
        ["Tray.Show"] = "Göster",
        ["Tray.Exit"] = "Çıkış",

        ["Update.PromptTitle"] = "Ensign Güncelleme",
        ["Update.PromptBody"] = "Yeni sürüm mevcut: v{0}\nMevcut sürüm: v{1}\n\nŞimdi indirip güncellemek ister misiniz?",
        ["Update.LightweightTitle"] = "Hafif Sürüm Mevcut",
        ["Update.LightweightBody"] = "Bilgisayarınızda .NET 10 Desktop Runtime kurulu görünüyor.\n\nİsterseniz çok daha hafif olan standart Ensign sürümüne geçiş yapabilirsiniz. Şimdi hafif sürümü indirip geçmek ister misiniz?",
        ["Update.LightweightNotFound"] = "GitHub Releases üzerinde hafif (.NET 10) sürüm bulunamadı."
    }.ToFrozenDictionary();

    private static readonly FrozenDictionary<string, string> En = new Dictionary<string, string>
    {
        ["Tab.Settings"] = "Settings",
        ["Tab.Voices"] = "Voice Preferences",
        ["Tab.Dlc"] = "DLC Packs",

        ["Section.SystemNetwork"] = "System & Network",
        ["Network.Checking"] = "Network: Checking...",
        ["Network.Online"] = "Network: Online",
        ["Network.Offline"] = "Network: Offline",
        ["Btn.Startup"] = "Startup",
        ["Btn.NetMonitor"] = "Net Monitor",
        ["Btn.ScreenLock"] = "Lock (Win+L)",
        ["Btn.ScreenLockTooltip"] = "Plays sound when screen locks (Win+L)",
        ["Btn.Farewell"] = "Farewell",

        ["Section.PowerBattery"] = "Power & Battery",
        ["Power.Checking"] = "Power: Checking...",
        ["Power.DesktopAc"] = "Power: Desktop (AC)",
        ["Power.AcConnected"] = "Power: AC Connected • {0}%",
        ["Power.Battery"] = "Power: Battery • {0}%",
        ["Btn.BatteryStartupLow"] = "Low Startup",
        ["Btn.BatteryLow"] = "Battery % Alert",
        ["Btn.PowerCable"] = "Plug / Unplug",
        ["Label.BatteryThreshold"] = "Low Battery Threshold",

        ["More.RunAtStartup"] = "Run at Windows Startup",
        ["More.AutoUpdate"] = "Auto Update",
        ["More.Language"] = "Language:",
        ["More.Tooltip"] = "More Settings",
        ["Version.Format"] = "Version: {0}",

        ["Voices.Preset"] = "Preset:",
        ["Voices.AddSound"] = "Add Sound",
        ["Voices.Folder"] = "Folder",
        ["Voices.AllPackSounds"] = "Choose from all installed packs (Everywhere)",
        ["Voices.Revert"] = "Revert",
        ["Voices.Save"] = "Save",
        ["Voices.Delete"] = "Delete",
        ["Voices.DeleteTooltip"] = "Hold to delete (only your custom sounds)",
        ["Voices.Edit"] = "Edit",
        ["Voices.Test"] = "Test",
        ["Voices.Stop"] = "Stop",
        ["Voices.Queued"] = "Queued",
        ["Voices.DropTooltip"] = "Click or drag and drop an audio file (.wav, .mp3, .m4a, .wma) here",
        ["Voices.PickTitle"] = "Select Sound for This Event",
        ["Voices.PickFilter"] = "Audio Files (*.wav;*.mp3;*.m4a;*.wma)|*.wav;*.mp3;*.m4a;*.wma",
        ["Voices.SoundNotFound"] = "Sound not found: {0} (Audio\\{1})",

        ["Preset.CyclopsDefault"] = "Cyclops (Default)",
        ["Preset.Custom"] = "Custom",

        ["Group.Basic"] = "General",
        ["Group.Battery"] = "Laptop Battery",
        ["Event.StartupOnline"] = "Startup (Online)",
        ["Event.StartupOffline"] = "Startup (Offline)",
        ["Event.NetworkLost"] = "Network lost",
        ["Event.NetworkRestored"] = "Network restored",
        ["Event.ScreenLock"] = "Lock (Win+L)",
        ["Event.ShutdownFarewell"] = "Farewell",
        ["Event.BatteryStartupLow"] = "Low battery startup",
        ["Event.BatteryLow"] = "Battery % drop",
        ["Event.PowerPlugged"] = "Power plugged",
        ["Event.PowerUnpluggedNormal"] = "Power unplugged",
        ["Event.PowerUnpluggedEarly"] = "Early unplug",

        ["Dlc.HeaderDefault"] = "GitHub sound pack catalog",
        ["Dlc.Refresh"] = "Refresh",
        ["Dlc.Loading"] = "Loading catalog...",
        ["Dlc.Empty"] = "No packs found in catalog yet.",
        ["Dlc.Listed"] = "{0} sound packs listed",
        ["Dlc.Download"] = "Download",
        ["Dlc.Redownload"] = "Re-download",
        ["Dlc.Apply"] = "Apply",
        ["Dlc.Update"] = "Update",
        ["Dlc.Downloading"] = "Downloading {0}... {1}%",
        ["Dlc.Downloaded"] = "{0} downloaded.",
        ["Dlc.DownloadError"] = "Download error: {0}",
        ["Dlc.FetchError"] = "Could not fetch catalog (offline or repo not ready).",

        ["Pack.DownloadingDefault"] = "Downloading Cyclops sound pack...",
        ["Pack.DownloadingDefaultPct"] = "Downloading Cyclops sound pack... {0}%",
        ["Pack.DefaultNotFound"] = "Cyclops pack not found (catalog is empty).",
        ["Pack.DefaultError"] = "Could not download Cyclops pack (offline or no catalog).",

        ["Shutdown.BlockingReason"] = "Playing farewell sound...",
        ["Tray.Show"] = "Show",
        ["Tray.Exit"] = "Exit",

        ["Update.PromptTitle"] = "Ensign Update",
        ["Update.PromptBody"] = "A new version is available: v{0}\nCurrent version: v{1}\n\nWould you like to download and update now?",
        ["Update.LightweightTitle"] = "Lightweight Version Available",
        ["Update.LightweightBody"] = ".NET 10 Desktop Runtime appears to be installed on your PC.\n\nYou can switch to the much lighter standard Ensign build. Would you like to download and switch to it now?",
        ["Update.LightweightNotFound"] = "Lightweight (.NET 10) build was not found on GitHub Releases."
    }.ToFrozenDictionary();

    private static readonly FrozenDictionary<string, string> De = new Dictionary<string, string>
    {
        ["Tab.Settings"] = "Einstellungen",
        ["Tab.Voices"] = "Sound-Optionen",
        ["Tab.Dlc"] = "DLC-Pakete",

        ["Section.SystemNetwork"] = "System & Netzwerk",
        ["Network.Checking"] = "Netzwerk: Wird geprüft...",
        ["Network.Online"] = "Netzwerk: Online",
        ["Network.Offline"] = "Netzwerk: Offline",
        ["Btn.Startup"] = "Start",
        ["Btn.NetMonitor"] = "Netz-Monitor",
        ["Btn.ScreenLock"] = "Sperre (Win+L)",
        ["Btn.ScreenLockTooltip"] = "Spielt Ton bei Bildschirmsperre (Win+L)",
        ["Btn.Farewell"] = "Abschied",

        ["Section.PowerBattery"] = "Strom & Akku",
        ["Power.Checking"] = "Strom: Wird geprüft...",
        ["Power.DesktopAc"] = "Strom: Desktop (AC)",
        ["Power.AcConnected"] = "Strom: Netzteil • {0}%",
        ["Power.Battery"] = "Strom: Akku • {0}%",
        ["Btn.BatteryStartupLow"] = "Niedrig-Start",
        ["Btn.BatteryLow"] = "Akku-%-Alarm",
        ["Btn.PowerCable"] = "Ladekabel",
        ["Label.BatteryThreshold"] = "Akku-Schwellenwert",

        ["More.RunAtStartup"] = "Mit Windows starten",
        ["More.AutoUpdate"] = "Auto-Update",
        ["More.Language"] = "Sprache:",
        ["More.Tooltip"] = "Weitere Einstellungen",
        ["Version.Format"] = "Version: {0}",

        ["Voices.Preset"] = "Vorlage:",
        ["Voices.AddSound"] = "Ton hinzufügen",
        ["Voices.Folder"] = "Ordner",
        ["Voices.AllPackSounds"] = "Aus allen installierten Paketen wählen",
        ["Voices.Revert"] = "Zurücksetzen",
        ["Voices.Save"] = "Speichern",
        ["Voices.Delete"] = "Löschen",
        ["Voices.DeleteTooltip"] = "Zum Löschen gedrückt halten (nur eigene Sounds)",
        ["Voices.Edit"] = "Ändern",
        ["Voices.Test"] = "Testen",
        ["Voices.Stop"] = "Stopp",
        ["Voices.Queued"] = "Warteschlange",
        ["Voices.DropTooltip"] = "Klicken oder Audiodatei (.wav, .mp3, .m4a, .wma) hierher ziehen",
        ["Voices.PickTitle"] = "Ton für dieses Ereignis wählen",
        ["Voices.PickFilter"] = "Audiodateien (*.wav;*.mp3;*.m4a;*.wma)|*.wav;*.mp3;*.m4a;*.wma",
        ["Voices.SoundNotFound"] = "Ton nicht gefunden: {0} (Audio\\{1})",

        ["Preset.CyclopsDefault"] = "Cyclops (Standard)",
        ["Preset.Custom"] = "Benutzerdefiniert",

        ["Group.Basic"] = "Allgemein",
        ["Group.Battery"] = "Laptop-Akku",
        ["Event.StartupOnline"] = "Start (Online)",
        ["Event.StartupOffline"] = "Start (Offline)",
        ["Event.NetworkLost"] = "Netzwerk getrennt",
        ["Event.NetworkRestored"] = "Netzwerk verbunden",
        ["Event.ScreenLock"] = "Sperre (Win+L)",
        ["Event.ShutdownFarewell"] = "Abschied",
        ["Event.BatteryStartupLow"] = "Niedriger Akkustart",
        ["Event.BatteryLow"] = "Akku-%-Abfall",
        ["Event.PowerPlugged"] = "Netzteil angeschlossen",
        ["Event.PowerUnpluggedNormal"] = "Netzteil getrennt",
        ["Event.PowerUnpluggedEarly"] = "Frühzeitig getrennt",

        ["Dlc.HeaderDefault"] = "GitHub-Soundpaket-Katalog",
        ["Dlc.Refresh"] = "Aktualisieren",
        ["Dlc.Loading"] = "Katalog wird geladen...",
        ["Dlc.Empty"] = "Noch keine Pakete im Katalog gefunden.",
        ["Dlc.Listed"] = "{0} Soundpakete aufgelistet",
        ["Dlc.Download"] = "Laden",
        ["Dlc.Redownload"] = "Erneut laden",
        ["Dlc.Apply"] = "Anwenden",
        ["Dlc.Update"] = "Update",
        ["Dlc.Downloading"] = "Lade {0}... {1}%",
        ["Dlc.Downloaded"] = "{0} heruntergeladen.",
        ["Dlc.DownloadError"] = "Download-Fehler: {0}",
        ["Dlc.FetchError"] = "Katalog nicht erreichbar (offline oder Repo nicht bereit).",

        ["Pack.DownloadingDefault"] = "Cyclops-Soundpaket wird geladen...",
        ["Pack.DownloadingDefaultPct"] = "Cyclops-Soundpaket wird geladen... {0}%",
        ["Pack.DefaultNotFound"] = "Cyclops-Paket nicht gefunden (Katalog leer).",
        ["Pack.DefaultError"] = "Cyclops-Paket konnte nicht geladen werden (offline).",

        ["Shutdown.BlockingReason"] = "Abschiedston wird abgespielt...",
        ["Tray.Show"] = "Anzeigen",
        ["Tray.Exit"] = "Beenden",

        ["Update.PromptTitle"] = "Ensign-Update",
        ["Update.PromptBody"] = "Eine neue Version ist verfügbar: v{0}\nAktuelle Version: v{1}\n\nJetzt herunterladen und aktualisieren?",
        ["Update.LightweightTitle"] = "Leichtgewichtige Version verfügbar",
        ["Update.LightweightBody"] = "Auf Ihrem PC scheint .NET 10 Desktop Runtime installiert zu sein.\n\nSie können zur deutlich leichteren Standardversion von Ensign wechseln. Jetzt herunterladen und wechseln?",
        ["Update.LightweightNotFound"] = "Leichtgewichtige (.NET 10) Version wurde auf GitHub Releases nicht gefunden."
    }.ToFrozenDictionary();
}
