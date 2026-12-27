using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using MonitorStick.Core;

namespace MonitorStick.UI;

public partial class ControlPanelWindow : Window
{
    private const double ArcCenterX = 170.0;
    private const double ArcBaseY = 128.0;
    private const double ArcRadiusX = 126.0;
    private const double ArcRadiusY = 92.0;
    private const double MinArcAngle = Math.PI * 0.14;
    private const double MaxArcAngle = Math.PI * 0.86;

    private readonly ControlPanelViewModel _viewModel;
    private readonly Action<Preset> _onPresetSelected;
    private readonly Action _onExitRequested;
    private readonly Action<double, double> _onWidgetPositionChanged;
    private readonly Action? _onRestartNowRequested;
    private bool _allowClose;
    private bool _isDraggingSun;

    public DateTime LastDeactivatedUtc { get; private set; } = DateTime.MinValue;

    public ControlPanelWindow(
        ControlPanelViewModel viewModel,
        Action<Preset> onPresetSelected,
        Action onExitRequested,
        Action<double, double> onWidgetPositionChanged,
        Action? onRestartNowRequested = null)
    {
        InitializeComponent();

        _viewModel = viewModel;
        _onPresetSelected = onPresetSelected;
        _onExitRequested = onExitRequested;
        _onWidgetPositionChanged = onWidgetPositionChanged;
        _onRestartNowRequested = onRestartNowRequested;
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

        Canvas.SetLeft(HorizonGlow, sunPos.X - HorizonGlow.Width / 2.0);
        Canvas.SetTop(HorizonGlow, 108);

        Canvas.SetLeft(Shimmer1, sunPos.X - Shimmer1.Width / 2.0);
        Canvas.SetTop(Shimmer1, 134);
        Canvas.SetLeft(Shimmer2, sunPos.X - Shimmer2.Width / 2.0);
        Canvas.SetTop(Shimmer2, 141);
        Canvas.SetLeft(Shimmer3, sunPos.X - Shimmer3.Width / 2.0);
        Canvas.SetTop(Shimmer3, 148);

        // Interpolace oblohy: Den (0.0) -> Západ slunce (0.5) -> Noc (1.0)
        if (t <= 0.5)
        {
            double k = t / 0.5;
            SkyTopStop.Color = LerpColor(Color.FromRgb(0x3B, 0x7D, 0xD8), Color.FromRgb(0x2E, 0x2A, 0x4A), k);
            SkyMidStop.Color = LerpColor(Color.FromRgb(0x7B, 0xC3, 0xE6), Color.FromRgb(0xC6, 0x6A, 0x5A), k);
            SkyHorizonStop.Color = LerpColor(Color.FromRgb(0xFF, 0xE5, 0xA6), Color.FromRgb(0xF4, 0xA9, 0x62), k);
            OceanTopStop.Color = LerpColor(Color.FromRgb(0x36, 0x74, 0x9C), Color.FromRgb(0x6D, 0x44, 0x54), k);
            OceanBottomStop.Color = LerpColor(Color.FromRgb(0x1D, 0x3D, 0x5C), Color.FromRgb(0x26, 0x23, 0x38), k);
        }
        else
        {
            double k = (t - 0.5) / 0.5;
            SkyTopStop.Color = LerpColor(Color.FromRgb(0x2E, 0x2A, 0x4A), Color.FromRgb(0x13, 0x16, 0x29), k);
            SkyMidStop.Color = LerpColor(Color.FromRgb(0xC6, 0x6A, 0x5A), Color.FromRgb(0x28, 0x22, 0x46), k);
            SkyHorizonStop.Color = LerpColor(Color.FromRgb(0xF4, 0xA9, 0x62), Color.FromRgb(0x52, 0x36, 0x5E), k);
            OceanTopStop.Color = LerpColor(Color.FromRgb(0x6D, 0x44, 0x54), Color.FromRgb(0x27, 0x21, 0x3C), k);
            OceanBottomStop.Color = LerpColor(Color.FromRgb(0x26, 0x23, 0x38), Color.FromRgb(0x12, 0x14, 0x22), k);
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
        var screen = System.Windows.Forms.Screen.FromPoint(
            new System.Drawing.Point((int)Math.Round(devicePoint.X), (int)Math.Round(devicePoint.Y)));

        if (screen is null)
        {
            return SystemParameters.WorkArea;
        }

        System.Drawing.Rectangle wa = screen.WorkingArea;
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

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Hide();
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
            LastDeactivatedUtc = DateTime.UtcNow;
            Hide();
        }
    }

    private void OnWindowClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            Hide();
        }
    }
}
