using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using MonitorStick.Core;
using MonitorStick.Interop;

namespace MonitorStick.UI;

public partial class ControlPanelWindow : Window
{
    private const double ArcCenterX = 170.0;
    private const double ArcBaseY = 124.0;
    private const double ArcRadiusX = 124.0;
    private const double ArcRadiusY = 84.0;
    private const double MinArcAngle = Math.PI * 0.14;
    private const double MaxArcAngle = Math.PI * 0.86;

    private readonly ControlPanelViewModel _viewModel;
    private readonly Action<Preset> _onPresetSelected;
    private readonly Action _onExitRequested;
    private readonly Action<double, double> _onWidgetPositionChanged;
    private readonly Action? _onRestartNowRequested;
    private readonly Action? _onHiddenToTray;
    private bool _allowClose;
    private bool _isDraggingSun;

    private readonly SolidColorBrush _dayAtmosphereBrush = new(Colors.Transparent);
    private readonly GradientStop _nightAtmosphereTopStop = new(Colors.Transparent, 0.0);
    private readonly GradientStop _nightAtmosphereBottomStop = new(Colors.Transparent, 1.0);
    private readonly LinearGradientBrush _nightAtmosphereBrush;

    public DateTime LastDeactivatedUtc { get; private set; } = DateTime.MinValue;

    public ControlPanelWindow(
        ControlPanelViewModel viewModel,
        Action<Preset> onPresetSelected,
        Action onExitRequested,
        Action<double, double> onWidgetPositionChanged,
        Action? onRestartNowRequested = null,
        Action? onHiddenToTray = null)
    {
        InitializeComponent();

        _nightAtmosphereBrush = new LinearGradientBrush
        {
            StartPoint = new System.Windows.Point(0.5, 0.0),
            EndPoint = new System.Windows.Point(0.5, 1.0),
            GradientStops = [_nightAtmosphereTopStop, _nightAtmosphereBottomStop],
        };

        _viewModel = viewModel;
        _onPresetSelected = onPresetSelected;
        _onExitRequested = onExitRequested;
        _onWidgetPositionChanged = onWidgetPositionChanged;
        _onRestartNowRequested = onRestartNowRequested;
        _onHiddenToTray = onHiddenToTray;
        DataContext = viewModel;

        BuildSunArcGeometry();
        UpdateSkyVisuals(_viewModel.SunProgress);
        _viewModel.SunProgressChanged += UpdateSkyVisuals;

        SkyHeroGrid.LostMouseCapture += OnSkyHeroLostMouseCapture;
        SizeChanged += OnWindowSizeChanged;
        Deactivated += OnWindowDeactivated;
        Closing += OnWindowClosing;
    }

    public void ShowAsPopupOrWidget(double? savedLeft, double? savedTop)
    {
        Topmost = true;
        UpdateLayout();
        UpdateSkyVisuals(_viewModel.SunProgress);

        if (_viewModel.IsAlwaysOnTop && savedLeft.HasValue && savedTop.HasValue)
        {
            ApplyClampedPosition(savedLeft.Value, savedTop.Value);
        }
        else
        {
            PositionNearTray();
        }

        if (!IsVisible)
        {
            Show();
        }

        // Po prvním Show() už WPF zná skutečnou ActualHeight (SizeToContent="Height").
        if (!_viewModel.IsAlwaysOnTop)
        {
            PositionNearTray();
        }
        else if (savedLeft.HasValue && savedTop.HasValue)
        {
            ApplyClampedPosition(savedLeft.Value, savedTop.Value);
        }

        Activate();
    }

    public void ApplyPinMode(bool isAlwaysOnTop, double? savedLeft, double? savedTop)
    {
        Topmost = true;

        if (isAlwaysOnTop)
        {
            if (savedLeft.HasValue && savedTop.HasValue)
            {
                ApplyClampedPosition(savedLeft.Value, savedTop.Value);
            }

            if (!IsVisible)
            {
                Show();
            }

            if (double.IsFinite(Left) && double.IsFinite(Top))
            {
                _onWidgetPositionChanged(Left, Top);
            }
        }
        else
        {
            PositionNearTray();
        }
    }

    public void CloseForShutdown()
    {
        _viewModel.SunProgressChanged -= UpdateSkyVisuals;
        SkyHeroGrid.LostMouseCapture -= OnSkyHeroLostMouseCapture;
        SizeChanged -= OnWindowSizeChanged;
        _allowClose = true;
        Close();
    }

    private void BuildSunArcGeometry()
    {
        var start = GetPointOnArc(0.0);
        var end = GetPointOnArc(1.0);

        var figure = new PathFigure { StartPoint = start, IsClosed = false };
        figure.Segments.Add(new ArcSegment
        {
            Point = end,
            Size = new System.Windows.Size(ArcRadiusX, ArcRadiusY),
            IsLargeArc = false,
            SweepDirection = SweepDirection.Clockwise,
        });

        SunArcPath.Data = new PathGeometry([figure]);
    }

    private static System.Windows.Point GetPointOnArc(double progress)
    {
        double t = Math.Clamp(progress, 0.0, 1.0);
        double angle = MinArcAngle + t * (MaxArcAngle - MinArcAngle);
        double x = ArcCenterX - ArcRadiusX * Math.Cos(angle);
        double y = ArcBaseY - ArcRadiusY * Math.Sin(angle);
        return new System.Windows.Point(x, y);
    }

    private void UpdateSkyVisuals(double progress)
    {
        double t = Math.Clamp(progress, 0.0, 1.0);
        var sunPos = GetPointOnArc(t);

        Canvas.SetLeft(SunOrb, sunPos.X - SunOrb.Width / 2.0);
        Canvas.SetTop(SunOrb, sunPos.Y - SunOrb.Height / 2.0);

        // Plynulý přechod slunce do tlumeného teplého/měsíčního tónu v noci
        double nightFactor = Math.Clamp((t - 0.55) / 0.45, 0.0, 1.0);
        SunInnerStop.Color = LerpColor(Color.FromRgb(0xFF, 0xF5, 0xD1), Color.FromRgb(0xFF, 0xD4, 0x9B), nightFactor);
        SunMidStop.Color = LerpColor(Color.FromRgb(0xF7, 0xBA, 0x5A), Color.FromRgb(0xDF, 0x92, 0x56), nightFactor);
        SunOuterStop.Color = LerpColor(Color.FromRgb(0xF3, 0x9C, 0x42), Color.FromRgb(0xC0, 0x62, 0x3D), nightFactor);
        SunGlowEffect.Color = LerpColor(Color.FromRgb(0xFF, 0xC2, 0x5C), Color.FromRgb(0xE0, 0x86, 0x4B), nightFactor);
        SunGlowEffect.Opacity = 0.92 - 0.28 * nightFactor;

        // Jemné hvězdy při západu a noci
        NightStarsCanvas.Opacity = Math.Clamp((t - 0.50) / 0.50, 0.0, 1.0) * 0.85;

        // Dynamická atmosféra nad malovanou ilustrací (bez alokací brushů při tažení)
        if (t < 0.35)
        {
            double k = (0.35 - t) / 0.35;
            byte alpha = (byte)Math.Round(k * 0.16 * 255.0);
            _dayAtmosphereBrush.Color = Color.FromArgb(alpha, 0xFF, 0xF0, 0xC8);
            if (!ReferenceEquals(SkyAtmosphereOverlay.Fill, _dayAtmosphereBrush))
            {
                SkyAtmosphereOverlay.Fill = _dayAtmosphereBrush;
            }
        }
        else if (t > 0.55)
        {
            double k = (t - 0.55) / 0.45;
            byte topAlpha = (byte)Math.Round(k * 0.62 * 255.0);
            byte bottomAlpha = (byte)Math.Round(k * 0.40 * 255.0);
            _nightAtmosphereTopStop.Color = Color.FromArgb(topAlpha, 0x10, 0x0A, 0x16);
            _nightAtmosphereBottomStop.Color = Color.FromArgb(bottomAlpha, 0x1C, 0x0C, 0x12);
            if (!ReferenceEquals(SkyAtmosphereOverlay.Fill, _nightAtmosphereBrush))
            {
                SkyAtmosphereOverlay.Fill = _nightAtmosphereBrush;
            }
        }
        else if (!ReferenceEquals(SkyAtmosphereOverlay.Fill, Brushes.Transparent))
        {
            SkyAtmosphereOverlay.Fill = Brushes.Transparent;
        }
    }

    private static Color LerpColor(Color a, Color b, double t)
    {
        byte r = (byte)Math.Round(a.R + (b.R - a.R) * t);
        byte g = (byte)Math.Round(a.G + (b.G - a.G) * t);
        byte bl = (byte)Math.Round(a.B + (b.B - a.B) * t);
        return Color.FromRgb(r, g, bl);
    }

    private void SkyHero_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _isDraggingSun = true;
        SkyHeroGrid.CaptureMouse();
        ApplySunPositionFromMouse(e.GetPosition(SkyHeroGrid));
    }

    private void SkyHero_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isDraggingSun)
        {
            return;
        }

        if (e.LeftButton != MouseButtonState.Pressed)
        {
            _isDraggingSun = false;
            SkyHeroGrid.ReleaseMouseCapture();
            return;
        }

        ApplySunPositionFromMouse(e.GetPosition(SkyHeroGrid));
    }

    private void SkyHero_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDraggingSun)
        {
            _isDraggingSun = false;
            SkyHeroGrid.ReleaseMouseCapture();
        }
    }

    private void OnSkyHeroLostMouseCapture(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _isDraggingSun = false;
    }

    private void OnWindowSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!_viewModel.IsAlwaysOnTop && IsVisible)
        {
            PositionNearTray();
        }
    }

    private void ApplySunPositionFromMouse(System.Windows.Point point)
    {
        double leftX = GetPointOnArc(0.0).X;
        double rightX = GetPointOnArc(1.0).X;
        double progress = (point.X - leftX) / (rightX - leftX);
        _viewModel.UpdateSunFromArc(progress);
    }

    private void PositionNearTray()
    {
        Rect workArea = SystemParameters.WorkArea;
        double width = ActualWidth > 0 ? ActualWidth : Width;
        double height = ActualHeight > 0 ? ActualHeight : 480;

        Left = workArea.Right - width - 8;
        Top = workArea.Bottom - height - 8;
    }

    private void ApplyClampedPosition(double left, double top)
    {
        if (!double.IsFinite(left) || !double.IsFinite(top))
        {
            PositionNearTray();
            return;
        }

        double width = ActualWidth > 0 ? ActualWidth : Width;
        double height = ActualHeight > 0 ? ActualHeight : 200;

        Rect area = GetNearestMonitorWorkArea(left + width / 2.0, top + height / 2.0);
        double maxX = Math.Max(area.Left, area.Right - width);
        double maxY = Math.Max(area.Top, area.Bottom - height);

        Left = Math.Clamp(left, area.Left, maxX);
        Top = Math.Clamp(top, area.Top, maxY);
    }

    private Rect GetNearestMonitorWorkArea(double dipCenterX, double dipCenterY)
    {
        PresentationSource? source = PresentationSource.FromVisual(this);
        Matrix toDevice = source?.CompositionTarget?.TransformToDevice ?? Matrix.Identity;
        Matrix fromDevice = source?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;

        System.Windows.Point devicePoint = toDevice.Transform(new System.Windows.Point(dipCenterX, dipCenterY));
        var pt = new User32.POINT
        {
            X = (int)Math.Round(devicePoint.X),
            Y = (int)Math.Round(devicePoint.Y),
        };

        IntPtr hMonitor = User32.MonitorFromPoint(pt, User32.MONITOR_DEFAULTTONEAREST);
        if (hMonitor == IntPtr.Zero)
        {
            return SystemParameters.WorkArea;
        }

        var monitorInfo = new User32.MONITORINFO
        {
            cbSize = (uint)Marshal.SizeOf<User32.MONITORINFO>(),
        };

        if (!User32.GetMonitorInfo(hMonitor, ref monitorInfo))
        {
            return SystemParameters.WorkArea;
        }

        User32.RECT wa = monitorInfo.rcWork;
        System.Windows.Point topLeft = fromDevice.Transform(new System.Windows.Point(wa.Left, wa.Top));
        System.Windows.Point bottomRight = fromDevice.Transform(new System.Windows.Point(wa.Right, wa.Bottom));
        return new Rect(topLeft, bottomRight);
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed)
        {
            return;
        }

        if (e.OriginalSource is DependencyObject source && HasInteractiveAncestor(source))
        {
            return;
        }

        DragMove();

        if (_viewModel.IsAlwaysOnTop && double.IsFinite(Left) && double.IsFinite(Top))
        {
            _onWidgetPositionChanged(Left, Top);
        }
    }

    private static bool HasInteractiveAncestor(DependencyObject current)
    {
        while (current is not null)
        {
            if (current is System.Windows.Controls.Primitives.ButtonBase)
            {
                return true;
            }

            current = LogicalTreeHelper.GetParent(current) ?? VisualTreeHelper.GetParent(current);
        }

        return false;
    }

    private void PresetButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button { Tag: Preset preset })
        {
            _onPresetSelected(preset);
        }
    }

    private void AddPresetButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.BeginAddPreset();
        FocusPresetNameTextBox();
    }

    private void PresetMenuRename_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.MenuItem { Tag: Preset preset })
        {
            _viewModel.BeginEditPreset(preset);
            FocusPresetNameTextBox();
        }
    }

    private void PresetMenuUpdateToCurrent_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.MenuItem { Tag: Preset preset })
        {
            _viewModel.UpdatePresetToCurrent(preset);
        }
    }

    private void PresetMenuDelete_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.MenuItem { Tag: Preset preset })
        {
            _viewModel.DeletePreset(preset);
        }
    }

    private void PresetMenuRestoreDefaults_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.RestoreDefaultPresets();
    }

    private void RestoreDefaultPresetsButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.RestoreDefaultPresets();
    }

    private void PresetEditorSave_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.CommitPresetEditor();
    }

    private void PresetEditorCancel_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.CancelPresetEditor();
    }

    private void PresetEditor_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            _viewModel.CancelPresetEditor();
        }
        else if (e.Key == Key.Enter && ReferenceEquals(e.OriginalSource, PresetNameTextBox))
        {
            e.Handled = true;
            _viewModel.CommitPresetEditor();
        }
    }

    private void FocusPresetNameTextBox()
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (_viewModel.IsPresetEditorOpen)
            {
                PresetNameTextBox.Focus();
                PresetNameTextBox.SelectAll();
            }
        });
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.CancelPresetEditor();
        Hide();
        _onHiddenToTray?.Invoke();
    }

    private void RestartNowButton_Click(object sender, RoutedEventArgs e)
    {
        _onRestartNowRequested?.Invoke();
    }

    private void ExitButton_Click(object sender, RoutedEventArgs e)
    {
        _onExitRequested();
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        if (!_viewModel.IsAlwaysOnTop && IsVisible)
        {
            _viewModel.CancelPresetEditor();
            LastDeactivatedUtc = DateTime.UtcNow;
            Hide();
            _onHiddenToTray?.Invoke();
        }
    }

    private void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            Hide();
            _onHiddenToTray?.Invoke();
        }
    }
}
