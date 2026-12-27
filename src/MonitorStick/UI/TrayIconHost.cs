using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using MonitorStick.Core;
using MonitorStick.Interop;

namespace MonitorStick.UI;

public sealed class TrayIconHost : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _contextMenu;
    private readonly Icon _icon;
    private readonly IntPtr _iconHandle;
    private Font? _boldMenuFont;
    private bool _disposed;

    public event Action? TogglePanelRequested;
    public event Action<Preset>? PresetSelected;
    public event Action? ExitRequested;

    public TrayIconHost()
    {
        (_icon, _iconHandle) = CreateTrayIcon();
        _contextMenu = BuildContextMenu();

        _notifyIcon = new NotifyIcon
        {
            Icon = _icon,
            Text = "MonitorStick — Jas a noční filtr",
            ContextMenuStrip = _contextMenu,
            Visible = true,
        };

        _notifyIcon.MouseClick += OnNotifyIconMouseClick;
    }

    public void ShowInfoBalloon(string title, string text)
    {
        if (_disposed)
        {
            return;
        }

        _notifyIcon.ShowBalloonTip(2500, title, text, ToolTipIcon.Info);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _notifyIcon.MouseClick -= OnNotifyIconMouseClick;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _contextMenu.Dispose();
        _boldMenuFont?.Dispose();
        _boldMenuFont = null;
        _icon.Dispose();

        if (_iconHandle != IntPtr.Zero)
        {
            User32.DestroyIcon(_iconHandle);
        }
    }

    private void OnNotifyIconMouseClick(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            TogglePanelRequested?.Invoke();
        }
    }

    private ContextMenuStrip BuildContextMenu()
    {
        var menu = new ContextMenuStrip();

        var openItem = new ToolStripMenuItem("Otevřít ovládání");
        _boldMenuFont = new Font(openItem.Font, FontStyle.Bold);
        openItem.Font = _boldMenuFont;
        openItem.Click += (_, _) => TogglePanelRequested?.Invoke();
        menu.Items.Add(openItem);

        menu.Items.Add(new ToolStripSeparator());

        foreach (Preset preset in BuiltInPresets.All)
        {
            var captured = preset;
            var label = $"{preset.DisplayName} ({preset.Adjustment.BrightnessPercent} % / {preset.Adjustment.WarmthPercent} %)";
            var item = new ToolStripMenuItem(label);
            item.Click += (_, _) => PresetSelected?.Invoke(captured);
            menu.Items.Add(item);
        }

        menu.Items.Add(new ToolStripSeparator());

        var exitItem = new ToolStripMenuItem("Ukončit MonitorStick");
        exitItem.Click += (_, _) => ExitRequested?.Invoke();
        menu.Items.Add(exitItem);

        return menu;
    }

    private static (Icon Icon, IntPtr Handle) CreateTrayIcon()
    {
        using var bitmap = new Bitmap(32, 32);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.Clear(Color.Transparent);

            using var bgBrush = new SolidBrush(Color.FromArgb(30, 34, 42));
            graphics.FillEllipse(bgBrush, 1, 1, 30, 30);

            using var ringPen = new Pen(Color.FromArgb(245, 190, 92), 2f);
            graphics.DrawEllipse(ringPen, 3, 3, 26, 26);

            using var sunBrush = new SolidBrush(Color.FromArgb(255, 214, 120));
            graphics.FillEllipse(sunBrush, 9, 9, 14, 14);

            using var shadeBrush = new SolidBrush(Color.FromArgb(30, 34, 42));
            graphics.FillEllipse(shadeBrush, 14, 7, 13, 13);
        }

        IntPtr handle = bitmap.GetHicon();
        return (Icon.FromHandle(handle), handle);
    }
}
