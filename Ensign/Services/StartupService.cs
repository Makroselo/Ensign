using System;
using Microsoft.Win32;

namespace Ensign.Services;

/// <summary>
/// Manages Windows startup registration under HKCU\Software\Microsoft\Windows\CurrentVersion\Run.
/// </summary>
public static class StartupService
{
    private const string RunKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string AppValueName = "Ensign";

    public static void SetRunAtStartup(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
            if (key is null)
                return;

            if (enable)
            {
                var exePath = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(exePath))
                {
                    key.SetValue(AppValueName, $"\"{exePath}\"");
                }
            }
            else
            {
                key.DeleteValue(AppValueName, throwOnMissingValue: false);
            }
        }
        catch
        {
            // Ignore registry access errors.
        }
    }

    public static void SyncStartupRegistration(bool enable)
    {
        if (enable)
        {
            SetRunAtStartup(true);
        }
    }
}
