using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Palitra.Tools.Adjustments;

namespace Palitra.App;

/// <summary>Draws the curves of the Curves adjustment and lets the mouse bend them.</summary>
internal sealed class CurvesEditor : StackPanel, IOperationEditor
{
    private static readonly CurvePoint[] Straight = [new(0, 0), new(255, 255)];
    private static readonly CurvesSettings Unchanged = new(CurvesMode.Luminosity, Straight, Straight, Straight, Straight);

    private readonly ComboBox _mode = new() { ItemsSource = new[] { "Luminosity", "RGB" }, SelectedIndex = 0, Width = 100 };
    private readonly TextBlock _at = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly CheckBox[] _channels = [.. new[] { "Red", "Green", "Blue" }.Select(n => new CheckBox { Content = n, IsChecked = true })];
    private readonly StackPanel _checks = new() { Orientation = Orientation.Horizontal, Spacing = 12 };
    private readonly Graph _graph;
    private CurvesSettings _value = Unchanged;
    private bool _showing;

    public CurvesEditor()
    {
        Spacing = 6;
        _graph = new Graph(this);
        _checks.Children.AddRange(_channels);
        DockPanel.SetDock(_at, Dock.Right);
        Children.Add(DialogFrame.Heading("Transfer Map"));
        Children.Add(new DockPanel { LastChildFill = false, Children = { _at, _mode } });
        Children.Add(_graph);
        Children.Add(_checks);
        Children.Add(new TextBlock { Text = "Tip: Right-click to remove control points." });
        foreach (var box in _channels) box.IsCheckedChanged += (_, _) => _graph.InvalidateVisual();
        _mode.SelectionChanged += (_, _) =>
        {
            if (_showing) return;
            Change(_value with { Mode = _mode.SelectedIndex == 1 ? CurvesMode.Rgb : CurvesMode.Luminosity });
        };
        Buttons = [DialogFrame.Push("Reset", () => Change(Unchanged with { Mode = _value.Mode }))];
        Show();
    }

    public event Action? Edited;
    public IEnumerable<Button> Buttons { get; }

    public AdjustmentParameters Value
    {
        get => _value;
        set
        {
            _value = (CurvesSettings)value;
            Show();
        }
    }

    private void Change(CurvesSettings value)
    {
        Value = value;
        Edited?.Invoke();
    }

    private void Show()
    {
        _showing = true;
        _mode.SelectedIndex = _value.Mode == CurvesMode.Rgb ? 1 : 0;
        // Kept in place, so that the window does not change its height.
        _checks.Opacity = _value.Mode == CurvesMode.Rgb ? 1 : 0;
        _checks.IsHitTestVisible = _value.Mode == CurvesMode.Rgb;
        _showing = false;
        _graph.InvalidateVisual();
    }

    /// <summary>The curves that a drag changes: 0 for luminosity, or 1 to 3 for the ticked colors.</summary>
    private List<int> Active => _value.Mode == CurvesMode.Luminosity ? [0]
        : [.. Enumerable.Range(1, 3).Where(i => _channels[i - 1].IsChecked == true)];

    private IReadOnlyList<CurvePoint> Points(int curve) => curve switch
    {
        0 => _value.Luminosity, 1 => _value.Red, 2 => _value.Green, _ => _value.Blue,
    };

    private void SetPoints(List<int> curves, IReadOnlyList<CurvePoint> points)
    {
        var value = _value;
        foreach (var curve in curves)
            value = curve switch
            {
                0 => value with { Luminosity = points }, 1 => value with { Red = points },
                2 => value with { Green = points }, _ => value with { Blue = points },
            };
        Change(value);
    }

    private sealed class Graph : Control
    {
        private const double Side = 280, Reach = 9;
        private readonly CurvesEditor _owner;
        /// <summary>The points apart from the one being dragged.</summary>
        private List<CurvePoint>? _others;
        /// <summary>The neighbours of the dragged point, which it cannot pass.</summary>
        private int _low, _high;

        public Graph(CurvesEditor owner)
        {
            _owner = owner;
            (Width, Height) = (Side, Side * .88);
            Cursor = new Cursor(StandardCursorType.Cross);
        }

        private Point Place(double input, double output) =>
            new(input / 255 * (Bounds.Width - 1) + .5, (255 - output) / 255 * (Bounds.Height - 1) + .5);

        private CurvePoint Read(Point p) => new(
            (byte)Math.Clamp(Math.Round(p.X / Bounds.Width * 255), 0, 255),
            (byte)Math.Clamp(Math.Round(255 - p.Y / Bounds.Height * 255), 0, 255));

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            var active = _owner.Active;
            if (active.Count == 0) return;
            e.Handled = true;
            var at = e.GetPosition(this);
            var points = _owner.Points(active[0]).ToList();
            var near = points.OrderBy(q => Point.Distance(Place(q.Input, q.Output), at)).First();
            var hit = Point.Distance(Place(near.Input, near.Output), at) <= Reach;
            if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed)
            {
                if (!hit || points.Count <= 2) return;
                points.Remove(near);
                _owner.SetPoints(active, points);
                return;
            }
            if (hit) points.Remove(near);
            var input = hit ? near.Input : Read(at).Input;
            // A point straight above or below another takes its place.
            points.RemoveAll(p => p.Input == input);
            _low = points.Where(p => p.Input < input).Select(p => p.Input + 1).DefaultIfEmpty(0).Max();
            _high = points.Where(p => p.Input > input).Select(p => p.Input - 1).DefaultIfEmpty(255).Min();
            _others = points;
            Drag(at);
        }

        private void Drag(Point at)
        {
            var point = Read(at);
            point = point with { Input = (byte)Math.Clamp((int)point.Input, _low, _high) };
            _owner.SetPoints(_owner.Active,
                [.. _others!.Append(point).OrderBy(p => p.Input)]);
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            var at = e.GetPosition(this);
            var point = Read(at);
            _owner._at.Text = $"({point.Input}, {point.Output})";
            if (_others is not null) Drag(at);
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e) => _others = null;
        protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) => _others = null;
        protected override void OnPointerExited(PointerEventArgs e) => _owner._at.Text = "";

        public override void Render(DrawingContext context)
        {
            var frame = new Rect(Bounds.Size).Deflate(.5);
            context.DrawRectangle(Palette.Brush(this, "Panel"), new Pen(Palette.Brush(this, "Muted"), 1), frame);
            var grid = new Pen(Palette.Brush(this, "Muted"), 1, new DashStyle([3, 2], 0));
            for (var i = 1; i < 4; i++)
            {
                var (x, y) = (Math.Round(frame.Width * i / 4) + .5, Math.Round(frame.Height * i / 4) + .5);
                context.DrawLine(grid, new Point(x, 0), new Point(x, frame.Bottom));
                context.DrawLine(grid, new Point(0, y), new Point(frame.Right, y));
            }
            var ink = Palette.Brush(this, "Ink");
            var rgb = _owner._value.Mode == CurvesMode.Rgb;
            var active = _owner.Active;
            using var clip = context.PushClip(new Rect(Bounds.Size));
            foreach (var curve in rgb ? new[] { 1, 2, 3 } : [0])
            {
                var on = active.Contains(curve);
                IBrush color = curve switch { 1 => Brushes.Red, 2 => Brushes.LimeGreen, 3 => Brushes.DodgerBlue, _ => ink };
                var points = _owner.Points(curve);
                var table = Curves.Table(points);
                var line = new StreamGeometry();
                using (var pen = line.Open())
                {
                    pen.BeginFigure(Place(0, table[0]), false);
                    for (var v = 1; v < 256; v++) pen.LineTo(Place(v, table[v]));
                    pen.EndFigure(false);
                }
                using var faded = context.PushOpacity(on ? 1 : .35);
                context.DrawGeometry(null, new Pen(color, on ? 2 : 1), line);
                if (!on) continue;
                foreach (var p in points)
                    context.FillRectangle(color, new Rect(Place(p.Input, p.Output) - new Point(3, 3), new Size(6, 6)));
            }
        }
    }
}
