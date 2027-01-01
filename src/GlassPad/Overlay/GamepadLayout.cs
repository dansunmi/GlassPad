using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using GlassPad.Input;

namespace GlassPad.Overlay;

internal sealed class GamepadLayout
{
    private readonly Canvas _canvas;
    private readonly List<(FrameworkElement Element, string Tag)> _buttons      = [];
    private readonly List<StickZone>                              _sticks        = [];
    private readonly List<FrameworkElement>                       _stickElements = [];
    // The active mode lives on the canvas, as in existing layout files.
    private readonly Dictionary<StickZone, Rect> _inactiveBounds = [];

    // 기본 레이아웃 (Reset용) — AllEditable 순서와 동일
    private readonly List<(FrameworkElement El, Rect Bounds)> _defaults = [];

    internal IReadOnlyList<(FrameworkElement Element, string Tag)> Buttons  => _buttons;
    internal IReadOnlyList<StickZone>        Sticks   => _sticks;
    internal DpadZone?                       Dpad     { get; private set; }
    internal event Action<FrameworkElement>? StickBoundsChanged;

    // 편집 가능한 전체 요소: 버튼 → 스틱 → D-pad 순
    internal IReadOnlyList<FrameworkElement> AllEditable
        => [.._buttons.Select(b => b.Element), .._stickElements];

    internal GamepadLayout(Canvas canvas) => _canvas = canvas;

    internal void Build(double w, double h)
    {
        _canvas.Children.Clear();
        _buttons.Clear();
        _sticks.Clear();
        _stickElements.Clear();
        _inactiveBounds.Clear();
        _defaults.Clear();
        Dpad = null;

        // ── Triggers ─────────────────────────────────────────────
        Pill("LT", 40,       35, 110, 55, "#B3505060");
        Pill("RT", w - 150,  35, 110, 55, "#B3505060");

        // ── Shoulder buttons ─────────────────────────────────────
        Pill("LB", 40,       100, 120, 48, "#B3607080");
        Pill("RB", w - 160,  100, 120, 48, "#B3607080");

        // ── D-Pad ────────────────────────────────────────────────
        DpadAt(175, h * 0.52);

        // ── Left stick ───────────────────────────────────────────
        Stick("LS", 260, h * 0.78, new Size(w, h));

        // ── A / B / X / Y ────────────────────────────────────────
        double fcx = w - 175, fcy = h * 0.52, fd = 83;
        Circle("Y", "#B3D4AC00", fcx,      fcy - fd, 75);
        Circle("X", "#B31A5FB0", fcx - fd, fcy,      75);
        Circle("B", "#B3C02020", fcx + fd, fcy,      75);
        Circle("A", "#B3108040", fcx,      fcy + fd, 75);

        // ── L3 / R3 — LB/RB 옆 (어깨 버튼 클러스터) ────────────────
        Circle("L3", "#B3304060", 190,     124, 44);
        Circle("R3", "#B3304060", w - 190, 124, 44);

        // ── Right stick ──────────────────────────────────────────
        Stick("RS", w - 300, h * 0.78, new Size(w, h));

        // ── Center cluster ───────────────────────────────────────
        Circle("⊟", "#B3404055", w / 2 - 115, h * 0.90, 52);
        Circle("⊙", "#B3908020", w / 2,        h * 0.88, 62);
        Circle("⊞", "#B3404055", w / 2 + 115, h * 0.90, 52);

        // 기본 위치 기록 (AllEditable 순서 그대로)
        foreach (var el in AllEditable)
            _defaults.Add((el, BoundsOf(el)));
    }

    // ── Reset / Save / Load ──────────────────────────────────────────

    internal void Reset()
    {
        foreach (var stick in _sticks)
        {
            stick.Cancel();
            stick.Floating = false;
            stick.Rectangular = true;
            stick.DeadZonePercent = StickZone.DefaultDeadZone;
        }
        _inactiveBounds.Clear();
        foreach (var (el, bounds) in _defaults)
        {
            ApplyBounds(el, bounds);
            el.Opacity    = 1.0;
            el.Visibility = Visibility.Visible;
        }
    }

    private static Rect BoundsOf(FrameworkElement el) =>
        new(Canvas.GetLeft(el), Canvas.GetTop(el), el.Width, el.Height);

    private static void ApplyBounds(FrameworkElement el, Rect bounds)
    {
        Canvas.SetLeft(el, bounds.Left);
        Canvas.SetTop(el, bounds.Top);
        el.Width = bounds.Width;
        el.Height = bounds.Height;
    }

    private static object WriteBounds(Rect bounds) => new
    {
        left = bounds.Left, top = bounds.Top, width = bounds.Width, height = bounds.Height,
    };

    private static Rect ReadBounds(JsonElement item) =>
        new(item.GetProperty("left").GetDouble(), item.GetProperty("top").GetDouble(),
            item.GetProperty("width").GetDouble(), item.GetProperty("height").GetDouble());

    internal void SaveLayout(string filePath, double opacity, int dpadMode = 4)
    {
        var items = _defaults.Select(d => WriteBounds(BoundsOf(d.El)));
        var sticks = _sticks.ToDictionary(s => s.Name, s => new
        {
            floating = s.Floating,
            inactiveBounds = _inactiveBounds.TryGetValue(s, out var bounds) ? WriteBounds(bounds) : null,
            areaShape = s.Rectangular ? "rectangle" : "ellipse",
            deadZonePercent = s.DeadZonePercent,
        });
        var root = new { opacity, dpadMode, sticks, elements = items };
        string? dir = System.IO.Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllText(filePath,
            JsonSerializer.Serialize(root, new JsonSerializerOptions { WriteIndented = true }));
    }

    internal void LoadLayout(string filePath, out double opacity, out int dpadMode)
    {
        opacity  = 1.0;
        dpadMode = 4;
        if (!File.Exists(filePath)) return;
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(filePath));
            var root      = doc.RootElement;
            if (root.TryGetProperty("opacity",  out var op)) opacity  = op.GetDouble();
            if (root.TryGetProperty("dpadMode", out var dm)) dpadMode = dm.GetInt32();
            root.TryGetProperty("sticks", out var settings);
            foreach (var stick in _sticks)
            {
                JsonElement options = default;
                if (settings.ValueKind == JsonValueKind.Object)
                    settings.TryGetProperty(stick.Name, out options);
                bool hasOptions = options.ValueKind == JsonValueKind.Object;
                stick.Floating = hasOptions && options.TryGetProperty("floating", out var mode)
                    && mode.ValueKind == JsonValueKind.True;
                // Discard any swap triggered by loading. Older files only know the active bounds.
                _inactiveBounds.Remove(stick);
                if (hasOptions && options.TryGetProperty("inactiveBounds", out var bounds)
                    && bounds.ValueKind == JsonValueKind.Object)
                    _inactiveBounds[stick] = ReadBounds(bounds);
                stick.Rectangular = !(hasOptions && options.TryGetProperty("areaShape", out var shape)
                    && shape.ValueKind == JsonValueKind.String && shape.GetString() == "ellipse");
                stick.DeadZonePercent = hasOptions && options.TryGetProperty("deadZonePercent", out var dead)
                    && dead.ValueKind == JsonValueKind.Number && dead.TryGetInt32(out int percent)
                    ? percent : StickZone.DefaultDeadZone;
            }
            if (!root.TryGetProperty("elements", out var els)) return;
            int i = 0;
            foreach (var item in els.EnumerateArray())
            {
                if (i >= _defaults.Count) break;
                var el = _defaults[i].El;
                ApplyBounds(el, ReadBounds(item));
                el.Opacity = opacity;
                i++;
            }
        }
        catch { /* corrupted file, ignore */ }
    }

    // ── Builder helpers ──────────────────────────────────────────────

    private void Pill(string tag, double x, double y, double bw, double bh, string color)
    {
        var el = new Border
        {
            Tag             = tag,
            Width           = bw,
            Height          = bh,
            Background      = Br(color),
            CornerRadius    = new CornerRadius(bh / 2),
            BorderBrush     = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)),
            BorderThickness = new Thickness(1.5),
            Child           = Lbl(tag, bh * 0.38),
            RenderTransformOrigin = new Point(0.5, 0.5),
        };
        Canvas.SetLeft(el, x);
        Canvas.SetTop(el, y);
        _canvas.Children.Add(el);
        _buttons.Add((el, tag));
    }

    private void Circle(string tag, string color, double cx, double cy, double d)
    {
        var g = new Grid
        {
            Tag    = tag,
            Width  = d,
            Height = d,
            RenderTransformOrigin = new Point(0.5, 0.5),
        };
        g.Children.Add(new Ellipse
        {
            Fill            = Br(color),
            Stroke          = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)),
            StrokeThickness = 1.5,
        });
        g.Children.Add(Lbl(tag, d * 0.32));
        Canvas.SetLeft(g, cx - d / 2);
        Canvas.SetTop(g,  cy - d / 2);
        _canvas.Children.Add(g);
        _buttons.Add((g, tag));
    }

    private void Stick(string name, double cx, double cy, Size screen)
    {
        var zone = new StickZone(name);
        _sticks.Add(zone);
        var el = zone.Element;
        Canvas.SetLeft(el, cx - StickZone.Outer / 2);
        Canvas.SetTop(el,  cy - StickZone.Outer / 2);
        var defaultFixed = BoundsOf(el);
        zone.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(StickZone.Floating)) return;
            var current = BoundsOf(el);
            if (!_inactiveBounds.TryGetValue(zone, out var next))
                next = zone.Floating
                    ? InitialFloatingArea(screen, current, current == defaultFixed, name == "LS")
                    : defaultFixed;
            _inactiveBounds[zone] = current;
            ApplyBounds(el, next);
            StickBoundsChanged?.Invoke(el);
        };
        _canvas.Children.Add(el);
        _stickElements.Add(el);
    }

    private static Rect InitialFloatingArea(Size screen, Rect stick, bool useCorner, bool left)
    {
        // Leave room for the center buttons and the D-pad on smaller screens.
        double width = Math.Min(320, screen.Width / 3);
        double height = Math.Min(210, screen.Height * .28);
        double maxX = screen.Width - width, maxY = screen.Height - height;
        const double inset = 10;
        if (useCorner) return new Rect(left ? inset : maxX - inset, maxY - inset, width, height);

        // A manually placed stick already marks the user's preferred thumb position.
        double x = stick.Left + (stick.Width - width) / 2;
        double y = stick.Top + (stick.Height - height) / 2;
        return new Rect(Math.Clamp(x, 0, maxX), Math.Clamp(y, 0, maxY), width, height);
    }

    private void DpadAt(double cx, double cy)
    {
        const double size = DpadZone.Base;
        Dpad = new DpadZone();
        var el = Dpad.Build();
        Canvas.SetLeft(el, cx - size / 2);
        Canvas.SetTop(el,  cy - size / 2);
        _canvas.Children.Add(el);
        _stickElements.Add(el);
    }

    private static TextBlock Lbl(string text, double size) => new()
    {
        Text                = text,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment   = VerticalAlignment.Center,
        Foreground          = new SolidColorBrush(Color.FromArgb(220, 255, 255, 255)),
        FontFamily          = new FontFamily("Segoe UI"),
        FontSize            = size,
        FontWeight          = FontWeights.Bold,
    };

    private static SolidColorBrush Br(string hex) =>
        new((Color)ColorConverter.ConvertFromString(hex));
}
