using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Ensign.Services;

/// <summary>
/// Applies Windows 11 DWM immersive dark mode, #1C1C1C background brush (prevents white flash),
/// and intercepts minimize to hide directly to the system tray.
/// </summary>
public static class WindowThemeHelper
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_CAPTION_COLOR = 35;
    private const int DarkBgColorRef = 0x001C1C1C; // COLORREF: 0x00BBGGRR
    private const int GCLP_HBRBACKGROUND = -10;
    private const int WM_ERASEBKGND = 0x0014;
    private const int WM_SYSCOMMAND = 0x0112;
    private const int SC_MINIMIZE = 0xF020;

    private static readonly IntPtr DarkBrush = CreateSolidBrush(DarkBgColorRef);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateSolidBrush(int crColor);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern int FillRect(IntPtr hDC, ref RECT lprc, IntPtr hbr);

    [DllImport("user32.dll", EntryPoint = "SetClassLongPtrW")]
    private static extern IntPtr SetClassLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", EntryPoint = "SetClassLongW")]
    private static extern IntPtr SetClassLong32(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    private static void SetDarkClassBackground(IntPtr hwnd)
    {
        if (DarkBrush == IntPtr.Zero)
            return;

        if (IntPtr.Size == 8)
            _ = SetClassLongPtr64(hwnd, GCLP_HBRBACKGROUND, DarkBrush);
        else
            _ = SetClassLong32(hwnd, GCLP_HBRBACKGROUND, DarkBrush);
    }

    public static void ApplyDarkTitleBar(Window window, Action? onMinimizeToTray = null)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero)
            return;

        int useDarkMode = 1;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDarkMode, sizeof(int));

        int captionColor = DarkBgColorRef;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref captionColor, sizeof(int));

        SetDarkClassBackground(hwnd);

        var source = HwndSource.FromHwnd(hwnd);
        source?.AddHook((IntPtr _, int msg, IntPtr wParam, IntPtr lParam, ref bool handled) =>
        {
            if (msg == WM_ERASEBKGND && DarkBrush != IntPtr.Zero)
            {
                if (GetClientRect(hwnd, out var rect))
                {
                    _ = FillRect(wParam, ref rect, DarkBrush);
                }
                handled = true;
                return new IntPtr(1);
            }

            if (msg == WM_SYSCOMMAND && onMinimizeToTray is not null &&
                (wParam.ToInt64() & 0xFFF0) == SC_MINIMIZE)
            {
                handled = true;
                onMinimizeToTray();
                return IntPtr.Zero;
            }

            return IntPtr.Zero;
        });
    }
}
