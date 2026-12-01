using System;
using System.Drawing;
using System.Windows.Forms;
using Application = System.Windows.Application;

namespace Ensign.Services;

/// <summary>
/// Manages the Windows system tray icon and context menu for Ensign.
/// </summary>
public sealed class TrayService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;

    public event Action? ShowRequested;
    public event Action? ExitRequested;

    public TrayService()
    {
        var menu = new ContextMenuStrip
        {
            Renderer = new DarkMenuRenderer(),
            ShowImageMargin = false
        };

        var showItem = new ToolStripMenuItem("Göster") { ForeColor = Color.WhiteSmoke };
        showItem.Click += (_, _) => ShowRequested?.Invoke();

        var exitItem = new ToolStripMenuItem("Çıkış") { ForeColor = Color.WhiteSmoke };
        exitItem.Click += (_, _) => ExitRequested?.Invoke();

        menu.Items.Add(showItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        _notifyIcon = new NotifyIcon
        {
            Text = "Ensign",
            Icon = LoadAppIcon(),
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                ShowRequested?.Invoke();
            }
        };
    }

    private static Icon LoadAppIcon()
    {
        try
        {
            var streamInfo = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/cyclops.ico"));
            if (streamInfo is not null)
                return new Icon(streamInfo.Stream);
        }
        catch
        {
        }

        return SystemIcons.Application;
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }

    private sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkColorTable()) { }
    }

    private sealed class DarkColorTable : ProfessionalColorTable
    {
        private static readonly Color Bg = Color.FromArgb(32, 32, 32);
        private static readonly Color Hover = Color.FromArgb(52, 52, 52);
        private static readonly Color Border = Color.FromArgb(65, 65, 65);

        public override Color ToolStripDropDownBackground => Bg;
        public override Color MenuBorder => Border;
        public override Color MenuItemBorder => Hover;
        public override Color MenuItemSelected => Hover;
        public override Color SeparatorDark => Border;
        public override Color SeparatorLight => Border;
    }
}
