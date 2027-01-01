using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace GlassPad.Input;

internal sealed class StickZone : INotifyPropertyChanged
{
    internal const double Outer = 119;
    internal const int DefaultDeadZone = 5;
    private const double Inner = 57;

    // Keep the capture surface stationary. Only the two inner visuals move.
    private readonly Grid _surface = new() { Width = Outer, Height = Outer };
    private readonly Path _area = new()
    {
        // A non-zero alpha must survive even at the minimum overlay opacity (15%).
        Fill = new SolidColorBrush(Color.FromArgb(16, 32, 32, 48)),
        Stroke = new SolidColorBrush(Color.FromArgb(150, 200, 226, 255)),
        StrokeDashArray = new DoubleCollection { 4, 3 },
        // The surface clips the outer half of this stroke at the touch boundary.
        StrokeThickness = 3,
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Top,
        Visibility = Visibility.Collapsed,
    };
    private readonly Ellipse _ring = new()
    {
        Fill = new SolidColorBrush(Color.FromArgb(184, 32, 32, 48)),
        Stroke = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)),
        StrokeThickness = 1.5,
    };
    private readonly Ellipse _nub = new()
    {
        Fill = new SolidColorBrush(Color.FromArgb(184, 144, 144, 152)),
        IsHitTestVisible = false,
    };
    private readonly TranslateTransform _ringTx = new();
    private readonly TranslateTransform _nubTx = new();
    private TouchDevice? _touch;
    private Point _origin;
    private double _travel;
    private bool _floating;
    private bool _rectangular = true;
    private int _deadZonePercent = DefaultDeadZone;

    internal string Name { get; }
    public string Label => Name == "LS" ? "Left stick" : "Right stick";
    public event PropertyChangedEventHandler? PropertyChanged;
    internal double X { get; private set; }
    internal double Y { get; private set; }
    internal event Action<StickZone>? Changed;

    public bool Floating
    {
        get => _floating;
        set
        {
            if (_floating == value) return;
            _floating = value;
            _area.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            _ring.IsHitTestVisible = !value;
            // Start touches on buttons, the D-pad and fixed sticks before floating areas.
            Panel.SetZIndex(_surface, value ? -1 : 0);
            UpdateGeometry();
            PropertyChanged?.Invoke(this, new(nameof(Floating)));
            PropertyChanged?.Invoke(this, new(nameof(Fixed)));
        }
    }

    public bool Fixed { get => !Floating; set => Floating = !value; }

    public bool Rectangular
    {
        get => _rectangular;
        set
        {
            if (_rectangular == value) return;
            _rectangular = value;
            if (Floating) UpdateGeometry();
            PropertyChanged?.Invoke(this, new(nameof(Rectangular)));
            PropertyChanged?.Invoke(this, new(nameof(Elliptical)));
        }
    }

    public bool Elliptical { get => !Rectangular; set => Rectangular = !value; }

    public int DeadZonePercent
    {
        get => _deadZonePercent;
        set
        {
            int clamped = Math.Clamp(value, 0, 30);
            if (_deadZonePercent == clamped) return;
            _deadZonePercent = clamped;
            PropertyChanged?.Invoke(this, new(nameof(DeadZonePercent)));
        }
    }

    internal StickZone(string name)
    {
        Name = name;
        _ring.RenderTransform = _ringTx;
        _nub.RenderTransform = _nubTx;
        _surface.Children.Add(_area);
        _surface.Children.Add(_ring);
        _surface.Children.Add(_nub);
        _surface.SizeChanged += (_, _) => UpdateGeometry();
        _surface.TouchDown += OnDown;
        _surface.TouchMove += OnMove;
        _surface.TouchUp += OnUp;
        _surface.LostTouchCapture += OnLost;
    }

    internal FrameworkElement Element => _surface;

    private void UpdateGeometry()
    {
        Cancel();
        var size = _surface.RenderSize;
        // Enlarging a floating touch area should not require a longer thumb movement.
        double diameter = Math.Min(size.Width, size.Height);
        if (Floating) diameter = Math.Min(diameter, Outer);
        _nub.Width = _nub.Height = diameter * Inner / Outer;
        _travel = (diameter - _nub.Width) / 2;
        _ring.Width = Floating ? diameter : double.NaN;
        _ring.Height = Floating ? diameter : double.NaN;
        _ring.Visibility = _nub.Visibility = Floating ? Visibility.Hidden : Visibility.Visible;
        // One boundary for hit testing, the dashed outline and the moving stick's clip.
        var bounds = new Rect(size);
        _surface.Clip = _area.Data = !Floating ? null
            : Rectangular ? new RectangleGeometry(bounds) : new EllipseGeometry(bounds);
    }

    private void OnDown(object? sender, TouchEventArgs e)
    {
        e.Handled = true;
        if (_touch is not null || _travel <= 0 || !e.TouchDevice.Capture(_surface)) return;
        _touch = e.TouchDevice;
        Point pos = e.GetTouchPoint(_surface).Position;
        var center = new Point(_surface.ActualWidth / 2, _surface.ActualHeight / 2);
        _origin = Floating ? pos : center;
        _ringTx.X = _origin.X - center.X;
        _ringTx.Y = _origin.Y - center.Y;
        _ring.Visibility = _nub.Visibility = Visibility.Visible;
        Apply(pos);
    }

    private void OnMove(object? sender, TouchEventArgs e)
    {
        if (e.TouchDevice != _touch) return;
        Apply(e.GetTouchPoint(_surface).Position);
        e.Handled = true;
    }

    private void OnUp(object? sender, TouchEventArgs e)
    {
        if (e.TouchDevice != _touch) return;
        Cancel();
        e.Handled = true;
    }

    private void OnLost(object? sender, TouchEventArgs e)
    {
        if (e.TouchDevice == _touch) Cancel();
    }

    private void Apply(Point pos)
    {
        Vector offset = pos - _origin;
        double distance = offset.Length;
        if (distance > _travel) offset *= _travel / distance;
        _nubTx.X = _ringTx.X + offset.X;
        _nubTx.Y = _ringTx.Y + offset.Y;

        // Remap the radial range outside the dead zone continuously from 0 to 1.
        double dead = Floating ? _travel * DeadZonePercent / 100 : 0;
        double length = Math.Min(distance, _travel);
        double magnitude = Math.Max(0, length - dead) / (_travel - dead);
        Vector axes = length > 0 ? offset * (magnitude / length) : default;
        X = axes.X;
        Y = axes.Y;
        Changed?.Invoke(this);
    }

    internal void Cancel()
    {
        if (_touch is null) return;
        var touch = _touch;
        _touch = null; // Releasing capture can synchronously raise LostTouchCapture.
        if (touch.Captured == _surface) touch.Capture(null);
        _ringTx.X = _ringTx.Y = _nubTx.X = _nubTx.Y = 0;
        if (Floating) _ring.Visibility = _nub.Visibility = Visibility.Hidden;
        X = Y = 0;
        Changed?.Invoke(this);
    }
}
