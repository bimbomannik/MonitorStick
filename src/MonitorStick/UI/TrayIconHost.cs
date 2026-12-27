using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using MonitorStick.Core;
using MonitorStick.Interop;

namespace MonitorStick.UI;

public sealed class TrayIconHost : IDisposable
{
    private readonly AppStrings _strings;
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _contextMenu;
    private readonly Icon _icon;
    private readonly IntPtr _iconHandle;

    private ToolStripMenuItem _openItem = null!;
    private readonly List<(Preset Preset, ToolStripMenuItem Item)> _presetItems = [];
    private ToolStripMenuItem _gammaRangeItem = null!;
    private ToolStripMenuItem _languageMenuItem = null!;
    private ToolStripMenuItem _langEnglishItem = null!;
    private ToolStripMenuItem _langCzechItem = null!;
    private ToolStripMenuItem _exitItem = null!;
    private Font? _boldMenuFont;
    private GammaRangeState _gammaRangeState;
    private bool _disposed;

    public event Action? TogglePanelRequested;
    public event Action<Preset>? PresetSelected;
    public event Action? ToggleExtendedRangeRequested;
    public event Action<AppLanguage>? LanguageSelected;
    public event Action? ExitRequested;

    public TrayIconHost(AppStrings strings, GammaRangeState initialGammaRangeState = GammaRangeState.Locked)
    {
        _strings = strings;
        _gammaRangeState = initialGammaRangeState;
        (_icon, _iconHandle) = CreateTrayIcon();
        _contextMenu = BuildContextMenu();

        _notifyIcon = new NotifyIcon
        {
            Icon = _icon,
            Text = _strings.TrayTooltip,
            ContextMenuStrip = _contextMenu,
            Visible = true,
        };

        _notifyIcon.MouseClick += OnNotifyIconMouseClick;
        _strings.LanguageChanged += OnLanguageChanged;
        ApplyLocalizedTexts();
    }

    public void UpdateGammaRangeState(GammaRangeState state)
    {
        _gammaRangeState = state;
        ApplyLocalizedTexts();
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
        _strings.LanguageChanged -= OnLanguageChanged;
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

    private void OnLanguageChanged(AppLanguage _)
    {
        ApplyLocalizedTexts();
    }

    private void ApplyLocalizedTexts()
    {
        if (_disposed)
        {
            return;
        }

        _notifyIcon.Text = _strings.TrayTooltip;
        _openItem.Text = _strings.TrayOpenControls;

        foreach (var (preset, item) in _presetItems)
        {
            item.Text = $"{_strings.GetPresetName(preset)} ({preset.Adjustment.BrightnessPercent} % / {preset.Adjustment.WarmthPercent} %)";
        }

        _gammaRangeItem.Text = _gammaRangeState switch
        {
            GammaRangeState.Unlocked => _strings.TrayDeepDimmingRestore,
            GammaRangeState.PendingRestart => _strings.TrayDeepDimmingPendingRestart,
            _ => _strings.TrayDeepDimmingUnlock,
        };
        _gammaRangeItem.Checked = _gammaRangeState is GammaRangeState.Unlocked or GammaRangeState.PendingRestart;

        _languageMenuItem.Text = _strings.TrayLanguage;
        _langEnglishItem.Checked = _strings.Language == AppLanguage.English;
        _langCzechItem.Checked = _strings.Language == AppLanguage.Czech;
        _exitItem.Text = _strings.TrayExit;
    }

    private ContextMenuStrip BuildContextMenu()
    {
        var menu = new ContextMenuStrip();

        _openItem = new ToolStripMenuItem();
        _boldMenuFont = new Font(_openItem.Font, FontStyle.Bold);
        _openItem.Font = _boldMenuFont;
        _openItem.Click += (_, _) => TogglePanelRequested?.Invoke();
        menu.Items.Add(_openItem);

        menu.Items.Add(new ToolStripSeparator());

        foreach (Preset preset in BuiltInPresets.All)
        {
            var captured = preset;
            var item = new ToolStripMenuItem();
            item.Click += (_, _) => PresetSelected?.Invoke(captured);
            _presetItems.Add((preset, item));
            menu.Items.Add(item);
        }

        menu.Items.Add(new ToolStripSeparator());

        _gammaRangeItem = new ToolStripMenuItem();
        _gammaRangeItem.Click += (_, _) => ToggleExtendedRangeRequested?.Invoke();
        menu.Items.Add(_gammaRangeItem);

        _languageMenuItem = new ToolStripMenuItem();
        _langEnglishItem = new ToolStripMenuItem("English");
        _langEnglishItem.Click += (_, _) => LanguageSelected?.Invoke(AppLanguage.English);
        _langCzechItem = new ToolStripMenuItem("Čeština");
        _langCzechItem.Click += (_, _) => LanguageSelected?.Invoke(AppLanguage.Czech);
        _languageMenuItem.DropDownItems.Add(_langEnglishItem);
        _languageMenuItem.DropDownItems.Add(_langCzechItem);
        menu.Items.Add(_languageMenuItem);

        _exitItem = new ToolStripMenuItem();
        _exitItem.Click += (_, _) => ExitRequested?.Invoke();
        menu.Items.Add(_exitItem);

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
