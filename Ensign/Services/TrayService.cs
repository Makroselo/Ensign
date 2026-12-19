using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Application = System.Windows.Application;

namespace Ensign.Services;

/// <summary>
/// Manages the Windows system tray icon and context menu for Ensign.
/// </summary>
public sealed class TrayService : IDisposable
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwcpRound = 2;

    private readonly NotifyIcon _notifyIcon;
    private readonly ToolStripMenuItem _showItem;
    private readonly ToolStripMenuItem _exitItem;

    public event Action? ShowRequested;
    public event Action? ExitRequested;

    public TrayService()
    {
        var menu = new ContextMenuStrip
        {
            Renderer = new DarkMenuRenderer(),
            ShowImageMargin = false,
            Font = new Font("Segoe UI", 9.5f),
            Padding = new Padding(4)
        };
        menu.HandleCreated += (_, _) => ApplyMenuWindowStyle(menu);

        _showItem = new ToolStripMenuItem(LocalizationService.Get("Tray.Show"))
        {
            ForeColor = Color.FromArgb(243, 244, 246),
            Padding = new Padding(10, 5, 18, 5)
        };
        _showItem.Click += (_, _) => ShowRequested?.Invoke();

        _exitItem = new ToolStripMenuItem(LocalizationService.Get("Tray.Exit"))
        {
            ForeColor = Color.FromArgb(243, 244, 246),
            Padding = new Padding(10, 5, 18, 5)
        };
        _exitItem.Click += (_, _) => ExitRequested?.Invoke();

        menu.Items.Add(_showItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_exitItem);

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
            {
                using var stream = streamInfo.Stream;
                return new Icon(stream);
            }
        }
        catch
        {
        }

        return SystemIcons.Application;
    }

    private static void ApplyMenuWindowStyle(ContextMenuStrip menu)
    {
        if (!menu.IsHandleCreated)
            return;

        try
        {
            int darkMode = 1;
            _ = DwmSetWindowAttribute(menu.Handle, DwmwaUseImmersiveDarkMode, ref darkMode, sizeof(int));
            int cornerPref = DwmwcpRound;
            _ = DwmSetWindowAttribute(menu.Handle, DwmwaWindowCornerPreference, ref cornerPref, sizeof(int));
        }
        catch
        {
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public void RefreshLanguage()
    {
        _showItem.Text = LocalizationService.Get("Tray.Show");
        _exitItem.Text = LocalizationService.Get("Tray.Exit");
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }

    private sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        private static readonly Color HoverFill = Color.FromArgb(52, 52, 52);
        private static readonly Color BorderColor = Color.FromArgb(58, 58, 58);
        private static readonly Color SeparatorColor = Color.FromArgb(50, 50, 50);

        public DarkMenuRenderer() : base(new DarkColorTable())
        {
            RoundedEdges = true;
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var rect = new Rectangle(2, 1, e.Item.Width - 4, e.Item.Height - 2);
            if (!e.Item.Selected)
                return;

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = CreateRoundedRect(rect, 4);
            using var brush = new SolidBrush(HoverFill);
            e.Graphics.FillPath(brush, path);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using var pen = new Pen(SeparatorColor);
            e.Graphics.DrawLine(pen, 8, y, e.Item.Width - 8, y);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            var rect = new Rectangle(0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
            using var pen = new Pen(BorderColor);
            e.Graphics.DrawRectangle(pen, rect);
        }

        private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    private sealed class DarkColorTable : ProfessionalColorTable
    {
        private static readonly Color Bg = Color.FromArgb(31, 31, 31);
        private static readonly Color Hover = Color.FromArgb(52, 52, 52);
        private static readonly Color Border = Color.FromArgb(58, 58, 58);

        public override Color ToolStripDropDownBackground => Bg;
        public override Color MenuBorder => Border;
        public override Color MenuItemBorder => Hover;
        public override Color MenuItemSelected => Hover;
        public override Color MenuItemSelectedGradientBegin => Hover;
        public override Color MenuItemSelectedGradientEnd => Hover;
        public override Color MenuItemPressedGradientBegin => Hover;
        public override Color MenuItemPressedGradientEnd => Hover;
        public override Color SeparatorDark => Border;
        public override Color SeparatorLight => Border;
    }
}
