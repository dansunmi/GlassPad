using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using GlassPad.Input;
using GlassPad.Overlay;

internal static class StickChecks
{
    internal static void Run()
    {
        var thread = new Thread(CheckSticks);
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
    }

    private static void CheckSticks()
    {
        // A hidden WPF source enables real touch capture without starting the driver.
        using var source = new HwndSource(new HwndSourceParameters("Stick checks", 1000, 640)
        {
            WindowStyle = unchecked((int)0x80000000), // WS_POPUP, without WS_VISIBLE
        });
        var canvas = new Canvas { Width = 1000, Height = 640 };
        var layout = new GamepadLayout(canvas);
        layout.Build(canvas.Width, canvas.Height);
        source.RootVisual = canvas;
        var left = layout.Sticks.Single(s => s.Name == "LS");
        var right = layout.Sticks.Single(s => s.Name == "RS");
        using var first = new Finger(1, source);
        using var second = new Finger(2, source);

        CheckModeSwitches(layout, left, right, canvas);
        foreach (var (width, height) in new[] { (119, 119), (180, 180), (44, 44), (210, 130) })
        {
            left.Element.Width = width;
            left.Element.Height = height;
            canvas.UpdateLayout();
            first.Down(left, width / 2.0, height / 2.0);
            Expect(left, 0, 0, $"center after resize to {width}x{height}");
            first.Move(left, width, height / 2.0);
            Expect(left, 1, 0, "full right");
            first.Up(left);
        }

        left.Floating = true;
        left.Element.Width = 210;
        left.Element.Height = 130;
        canvas.UpdateLayout();
        first.Down(left, 170, 50);
        Expect(left, 0, 0, "off-center first touch");
        first.Move(left, 171, 51);
        Expect(left, 0, 0, "small movement within the radial dead zone");
        first.Move(left, 170, 50 - 31 * .525);
        Expect(left, 0, -.5, "half range outside 5% dead zone");
        first.Move(left, 270, -50);
        Expect(left, Math.Sqrt(.5), -Math.Sqrt(.5), "diagonal outside touch area");
        second.Down(right, 59.5, 90.5);
        Expect(right, 0, 1, "independent fixed stick");
        first.Up(left);
        Expect(left, 0, 0, "release");
        Expect(right, 0, 1, "other finger still held");
        second.Capture(null);
        Expect(right, 0, 0, "lost capture");
        left.DeadZonePercent = 0;
        first.Down(left, 42, 80);
        Expect(left, 0, 0, "new origin");
        first.Move(left, 42.31, 80);
        Expect(left, .01, 0, "zero dead zone");
        left.Cancel();
        Expect(left, 0, 0, "cancel when entering edit mode");
        if (first.Captured != null) throw new Exception("Cancelled stick kept touch capture.");

        // Test the actual hit area before routing touches: RaiseEvent alone bypasses hit testing.
        right.Floating = true;
        foreach (var stick in layout.Sticks)
        {
            var area = stick.Element;
            stick.Rectangular = false;
            Canvas.SetLeft(area, stick == left ? 0 : canvas.Width - area.Width);
            Canvas.SetTop(area, canvas.Height - area.Height);
            canvas.UpdateLayout();
            var corner = new Point(stick == left ? 1 : area.Width - 1, area.Height - 1);
            if (area.InputHitTest(corner) != null) throw new Exception("Ellipse accepted a corner touch.");
            stick.Rectangular = true;
            canvas.UpdateLayout();
            if (area.InputHitTest(corner) == null || area.InputHitTest(new Point(-1, 1)) != null)
                throw new Exception($"{stick.Name}: rectangle does not match its bounds.");
            first.Down(stick, corner.X, corner.Y);
            Expect(stick, 0, 0, "neutral at bottom corner");
            first.Move(stick, corner.X, corner.Y - 31);
            Expect(stick, 0, -1, "full up from bottom corner");
            first.Up(stick);
        }
        right.Rectangular = false;
        right.Floating = false;

        var a = layout.Buttons.Single(b => b.Tag == "A").Element;
        Canvas.SetLeft(a, Canvas.GetLeft(left.Element) + 60);
        Canvas.SetTop(a, Canvas.GetTop(left.Element) + 25);
        canvas.UpdateLayout();
        var hit = VisualTreeHelper.HitTest(canvas, a.TranslatePoint(new Point(32, 32), canvas))?.VisualHit;
        if (hit is null || !a.IsAncestorOf(hit)) throw new Exception("Floating area covered the A button.");

        CheckLayout(layout, left, right);
        Console.WriteLine("PASS WPF sticks: automatic expansion, independent mode layouts, resize, touch shapes, corners, floating origin, dead zone, capture, overlap and saved layouts.");
    }

    private static void CheckModeSwitches(GamepadLayout layout, StickZone left, StickZone right, Canvas canvas)
    {
        static Rect Bounds(StickZone stick) => new(Canvas.GetLeft(stick.Element), Canvas.GetTop(stick.Element),
            stick.Element.Width, stick.Element.Height);

        var originalLeft = Bounds(left);
        var originalRight = Bounds(right);
        left.Floating = true;
        var expanded = Bounds(left);
        if (!left.Rectangular || expanded.Left != 10 || expanded.Bottom != canvas.Height - 10 || expanded.Width != 320 ||
            expanded.Height <= originalLeft.Height || Bounds(right) != originalRight)
            throw new Exception("Left floating area did not expand into an inset rectangle.");
        right.Floating = true;
        if (!right.Rectangular || Bounds(right).BottomRight != new Point(canvas.Width - 10, canvas.Height - 10)
            || Bounds(right).Size != expanded.Size)
            throw new Exception("Right floating area did not match the left.");
        canvas.UpdateLayout();
        foreach (var stick in layout.Sticks)
        {
            bool Hit(double x, double y) => stick.Element.InputHitTest(
                canvas.TranslatePoint(new Point(x, y), stick.Element)) != null;
            double sideX = stick == left ? 11 : canvas.Width - 11;
            double gapX = stick == left ? 9 : canvas.Width - 9;
            if (!Hit(sideX, canvas.Height - 11) || Hit(gapX, canvas.Height - 11) || Hit(sideX, canvas.Height - 9))
                throw new Exception($"{stick.Name}: the 10-pixel inset did not match the touch boundary.");
        }
        left.Rectangular = false;
        left.Fixed = true;
        right.Fixed = true;
        if (Bounds(left) != originalLeft || Bounds(right) != originalRight)
            throw new Exception("Returning to fixed did not restore both sticks.");
        left.Floating = true;
        if (left.Rectangular) throw new Exception("Switching modes overwrote the selected ellipse.");

        layout.Reset();
        Canvas.SetLeft(left.Element, 365);
        Canvas.SetTop(left.Element, 230);
        var moved = Bounds(left);
        left.Floating = true;
        var centered = Bounds(left);
        if (Math.Abs(centered.Left + centered.Width / 2 - (moved.Left + moved.Width / 2)) > .001 ||
            Math.Abs(centered.Top + centered.Height / 2 - (moved.Top + moved.Height / 2)) > .001)
            throw new Exception("Manually placed stick lost its center during expansion.");
        left.Element.Width = 100;
        left.Element.Height = 90;
        Canvas.SetLeft(left.Element, 12);
        var custom = Bounds(left);
        left.Fixed = true;
        if (Bounds(left) != moved) throw new Exception("Fixed stick lost its custom position.");
        left.Floating = true;
        if (Bounds(left) != custom) throw new Exception("Floating stick lost its custom size or position.");
        layout.Reset();
        left.Floating = true;
        if (Bounds(left) != expanded) throw new Exception("Reset did not clear the custom floating area.");
        layout.Reset();
    }

    private static void CheckLayout(GamepadLayout layout, StickZone left, StickZone right)
    {
        string path = Path.GetTempFileName();
        try
        {
            left.DeadZonePercent = 17;
            var rightWidth = right.Element.Width;
            right.Floating = true;
            right.Element.Width = 248;
            right.Fixed = true;
            layout.SaveLayout(path, .65, 8);
            layout.Reset();
            if (left.Floating || !left.Rectangular || !right.Rectangular || left.DeadZonePercent != 5)
                throw new Exception("Stick reset failed.");
            layout.LoadLayout(path, out double opacity, out int dpad);
            if (!left.Floating || right.Floating || !left.Rectangular || right.Rectangular
                || left.DeadZonePercent != 17 || right.DeadZonePercent != 5
                || left.Element.Width != 210 || left.Element.Height != 130 || opacity != .65 || dpad != 8)
                throw new Exception("Saved stick settings did not round-trip.");

            left.Fixed = true;
            right.Floating = true;
            if (Canvas.GetLeft(left.Element) != 200.5 || left.Element.Width != 210 || right.Element.Width != 248)
                throw new Exception("Inactive mode positions or sizes did not survive saving.");
            left.Floating = true;
            right.Fixed = true;
            if (Canvas.GetLeft(left.Element) != 0 || right.Element.Width != rightWidth)
                throw new Exception("Restored layout drifted on a second mode switch.");

            var legacy = JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            legacy["sticks"]!["LS"]!.AsObject().Remove("areaShape");
            legacy["sticks"]!["LS"]!.AsObject().Remove("inactiveBounds");
            File.WriteAllText(path, legacy.ToJsonString());
            layout.LoadLayout(path, out _, out _);
            if (!left.Floating || !left.Rectangular || left.DeadZonePercent != 17 || left.Element.Width != 210)
                throw new Exception("Floating layouts without a shape should default to a rectangle.");
            left.Fixed = true;
            if (left.Element.Width != StickZone.Outer) throw new Exception("Missing fixed bounds did not use the default.");

            legacy.Remove("sticks");
            File.WriteAllText(path, legacy.ToJsonString());
            layout.LoadLayout(path, out _, out _);
            if (left.Floating || right.Floating || !left.Rectangular || !right.Rectangular
                || left.Element.Width != 210 || left.DeadZonePercent != 5)
                throw new Exception("Legacy layout should keep its size and use fixed sticks.");
        }
        finally { File.Delete(path); }
    }

    private static void Expect(StickZone stick, double x, double y, string label)
    {
        if (!(Math.Abs(stick.X - x) < 1e-6 && Math.Abs(stick.Y - y) < 1e-6))
            throw new Exception($"{label}: expected ({x}, {y}), got ({stick.X}, {stick.Y}).");
    }

    private sealed class Finger : TouchDevice, IDisposable
    {
        private Point _position;
        internal Finger(int id, PresentationSource source) : base(id)
        {
            SetActiveSource(source);
            Activate();
        }

        public override TouchPoint GetTouchPoint(IInputElement? relativeTo) =>
            new(this, _position, new Rect(_position, new Size(1, 1)), TouchAction.Move);
        public override TouchPointCollection GetIntermediateTouchPoints(IInputElement? relativeTo) => new();

        internal void Down(StickZone stick, double x, double y)
        {
            _position = new Point(x, y);
            Send(stick, UIElement.TouchDownEvent);
            if (Captured != stick.Element) throw new Exception("Stick failed to capture finger.");
        }

        internal void Move(StickZone stick, double x, double y)
        {
            _position = new Point(x, y);
            Send(stick, UIElement.TouchMoveEvent);
        }

        internal void Up(StickZone stick) => Send(stick, UIElement.TouchUpEvent);
        private void Send(StickZone stick, RoutedEvent evt) =>
            stick.Element.RaiseEvent(new TouchEventArgs(this, Environment.TickCount) { RoutedEvent = evt });
        public void Dispose() => Deactivate();
    }
}
