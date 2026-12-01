#pragma warning disable SYSLIB0014

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;

namespace Ensign.Services;

/// <summary>
/// Zero-dependency GitHub Releases auto-updater using HttpWebRequest, WebClient, and Regex.
/// </summary>
public static class AutoUpdater
{
    private const string RepoOwner = "Makroselo";
    private const string RepoName = "Ensign";
    private const string StandaloneAssetName = "Ensign-Standalone.exe";
    private const string DependentAssetName = "Ensign.exe";
    private const int RequestTimeoutMs = 5000;

    private sealed record ReleaseInfo(Version Version, string TagText, string? StandaloneUrl, string? DependentUrl);

    public static bool IsStandaloneBuild()
    {
#if ENSIGN_STANDALONE
        return true;
#else
        var coreLibPath = typeof(object).Assembly.Location;
        if (string.IsNullOrWhiteSpace(coreLibPath))
            return true;

        return !coreLibPath.Contains(@"\dotnet\shared\", StringComparison.OrdinalIgnoreCase) &&
               !coreLibPath.Contains(@"/dotnet/shared/", StringComparison.OrdinalIgnoreCase);
#endif
    }

    public static bool IsDotNet10DesktopRuntimeInstalled()
    {
        try
        {
            var candidates = new[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "shared", "Microsoft.WindowsDesktop.App"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "dotnet", "shared", "Microsoft.WindowsDesktop.App")
            };

            foreach (var dir in candidates)
            {
                if (!Directory.Exists(dir))
                    continue;

                foreach (var subDir in Directory.EnumerateDirectories(dir))
                {
                    var folderName = Path.GetFileName(subDir);
                    if (folderName.StartsWith("10.", StringComparison.Ordinal))
                        return true;
                }
            }
        }
        catch
        {
            // Ignore filesystem errors.
        }

        return false;
    }

    public static async Task CheckForUpdatesAsync(Window owner)
    {
#if DEBUG
        await Task.CompletedTask;
        return;
#else
        try
        {
            var release = await FetchLatestReleaseAsync().ConfigureAwait(false);
            if (release is null)
                return;

            var currentVersion = NormalizeVersion(Assembly.GetExecutingAssembly().GetName().Version);
            if (release.Version <= currentVersion)
                return;

            bool isStandalone = IsStandaloneBuild();
            var downloadUrl = isStandalone
                ? release.StandaloneUrl ?? release.DependentUrl
                : release.DependentUrl ?? release.StandaloneUrl;

            if (string.IsNullOrWhiteSpace(downloadUrl))
                return;

            var result = await owner.Dispatcher.InvokeAsync(() =>
                MessageBox.Show(
                    owner,
                    $"Yeni sürüm mevcut: v{release.TagText}\nMevcut sürüm: v{currentVersion.Major}.{currentVersion.Minor}.{currentVersion.Build}\n\nŞimdi indirip güncellemek ister misiniz?",
                    "Ensign Güncelleme",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Information));

            if (result != MessageBoxResult.Yes)
                return;

            await DownloadAndApplyAsync(owner, downloadUrl).ConfigureAwait(false);
        }
        catch
        {
            // Silently ignore network, API rate limit, or timeout failures.
        }
#endif
    }

    public static async Task<bool> SwitchToLightweightAsync(Window owner)
    {
        try
        {
            var release = await FetchLatestReleaseAsync().ConfigureAwait(false);
            if (release is null || string.IsNullOrWhiteSpace(release.DependentUrl))
            {
                await owner.Dispatcher.InvokeAsync(() =>
                    MessageBox.Show(
                        owner,
                        "GitHub Releases üzerinde hafif (.NET 10) sürüm bulunamadı.",
                        "Ensign",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning));
                return false;
            }

            await DownloadAndApplyAsync(owner, release.DependentUrl).ConfigureAwait(false);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static async Task<ReleaseInfo?> FetchLatestReleaseAsync()
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

        var url = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";
        var request = (HttpWebRequest)WebRequest.Create(url);
        request.Method = "GET";
        request.UserAgent = "Ensign-AutoUpdater";
        request.Accept = "application/vnd.github+json";
        request.Timeout = RequestTimeoutMs;
        request.ReadWriteTimeout = RequestTimeoutMs;

        string json;
        using (var response = (HttpWebResponse)await request.GetResponseAsync().ConfigureAwait(false))
        await using (var stream = response.GetResponseStream())
        {
            if (stream is null)
                return null;

            using var reader = new StreamReader(stream, Encoding.UTF8);
            json = await reader.ReadToEndAsync().ConfigureAwait(false);
        }

        var tagMatch = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);
        if (!tagMatch.Success)
            return null;

        var rawTag = tagMatch.Groups[1].Value.Trim().TrimStart('v', 'V');
        if (!Version.TryParse(rawTag, out var parsedVersion))
            return null;

        var normalizedVersion = NormalizeVersion(parsedVersion);
        var exeUrls = new List<string>();
        foreach (Match m in Regex.Matches(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+\\.exe)\"", RegexOptions.IgnoreCase))
        {
            exeUrls.Add(m.Groups[1].Value.Replace("\\/", "/"));
        }

        string? standaloneUrl = null;
        string? dependentUrl = null;

        foreach (var exeUrl in exeUrls)
        {
            var fileName = Path.GetFileName(new Uri(exeUrl).AbsolutePath);
            if (string.Equals(fileName, StandaloneAssetName, StringComparison.OrdinalIgnoreCase))
            {
                standaloneUrl = exeUrl;
            }
            else if (string.Equals(fileName, DependentAssetName, StringComparison.OrdinalIgnoreCase))
            {
                dependentUrl = exeUrl;
            }
        }

        if (standaloneUrl is null && dependentUrl is null && exeUrls.Count > 0)
        {
            dependentUrl = exeUrls[0];
        }

        return new ReleaseInfo(normalizedVersion, rawTag, standaloneUrl, dependentUrl);
    }

    private static async Task DownloadAndApplyAsync(Window owner, string downloadUrl)
    {
        var currentExe = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(currentExe) || !File.Exists(currentExe))
            return;

        var tempExe = Path.Combine(Path.GetTempPath(), $"Ensign_Update_{Guid.NewGuid():N}.exe");

        try
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            using (var client = new WebClient())
            {
                client.Headers[HttpRequestHeader.UserAgent] = "Ensign-AutoUpdater";
                await client.DownloadFileTaskAsync(new Uri(downloadUrl), tempExe).ConfigureAwait(false);
            }

            if (!IsValidPeExecutable(tempExe))
            {
                TryDeleteFile(tempExe);
                await owner.Dispatcher.InvokeAsync(() =>
                    MessageBox.Show(
                        owner,
                        "İndirilen güncelleme dosyası geçerli bir çalıştırılabilir dosya değil.",
                        "Ensign Güncelleme Hatası",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning));
                return;
            }

            LaunchReplaceAndRestartScript(Environment.ProcessId, tempExe, currentExe);

            await owner.Dispatcher.InvokeAsync(() =>
            {
                if (owner is MainWindow main)
                {
                    main.BeginUpdateShutdown();
                }
                else
                {
                    Application.Current.Shutdown();
                }
            });
        }
        catch
        {
            TryDeleteFile(tempExe);
            await owner.Dispatcher.InvokeAsync(() =>
                MessageBox.Show(
                    owner,
                    "Güncelleme indirilirken bir hata oluştu.",
                    "Ensign Güncelleme Hatası",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning));
        }
    }

    private static bool IsValidPeExecutable(string filePath)
    {
        try
        {
            var info = new FileInfo(filePath);
            if (!info.Exists || info.Length < 10_000)
                return false;

            Span<byte> header = stackalloc byte[2];
            using var fs = File.OpenRead(filePath);
            return fs.Read(header) == 2 && header[0] == 0x4D && header[1] == 0x5A;
        }
        catch
        {
            return false;
        }
    }

    private static void LaunchReplaceAndRestartScript(int currentPid, string tempExe, string targetExe)
    {
        string Esc(string path) => path.Replace("'", "''");

        var psScript = $@"
Wait-Process -Id {currentPid} -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 300
$moved = $false
for ($i = 0; $i -lt 10; $i++) {{
    try {{
        Move-Item -LiteralPath '{Esc(tempExe)}' -Destination '{Esc(targetExe)}' -Force -ErrorAction Stop
        $moved = $true
        break
    }} catch {{
        Start-Sleep -Milliseconds 400
    }}
}}
if ($moved -and (Test-Path -LiteralPath '{Esc(targetExe)}')) {{
    Start-Process -FilePath '{Esc(targetExe)}'
}}
";

        var encodedCommand = Convert.ToBase64String(Encoding.Unicode.GetBytes(psScript));
        Process.Start(new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -WindowStyle Hidden -EncodedCommand {encodedCommand}",
            UseShellExecute = false,
            CreateNoWindow = true
        });
    }

    private static Version NormalizeVersion(Version? v)
    {
        if (v is null)
            return new Version(0, 0, 0, 0);

        return new Version(
            Math.Max(0, v.Major),
            Math.Max(0, v.Minor),
            Math.Max(0, v.Build),
            Math.Max(0, v.Revision));
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Ignore cleanup errors.
        }
    }
}
