using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Palitra.Tools.Adjustments;

namespace Palitra.App;

/// <summary>The Levels adjustment: how many pixels have each brightness, and the points that stretch it.</summary>
internal sealed class LevelsEditor : StackPanel, IOperationEditor
{
    private static readonly LevelsChannel Same = new(0, 255, 1, 0, 255);
    private readonly Histogram _histogram;
    private readonly CheckBox[] _channels = [.. "RGB".Select(c => new CheckBox { Content = c.ToString(), IsChecked = true })];
    private readonly NumericUpDown _inWhite = Number(1, 255), _inBlack = Number(0, 254),
        _outWhite = Number(0, 255), _outBlack = Number(0, 255), _gamma = Number(.1m, 10, .1m, "0.00");
    private readonly HistogramView _before, _after;
    private readonly LevelBar _input = new(2), _output = new(3);
    private LevelsSettings _value = new(Same, Same, Same, Same);
    private bool _showing;

    public LevelsEditor(Histogram histogram)
    {
        _histogram = histogram;
        Spacing = 8;
        _before = new HistogramView(mirrored: true) { Channels = [histogram.Red, histogram.Green, histogram.Blue] };
        _after = new HistogramView(mirrored: false);

        static Control Column(string title, Control body, double width)
        {
            var heading = DialogFrame.Heading(title);
            DockPanel.SetDock(heading, Dock.Top);
            heading.Margin = new Thickness(0, 0, 0, 6);
            return new DockPanel { Width = width, Children = { heading, body } };
        }
        static Control Numbers(Control top, Control? middle, Control bottom)
        {
            var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto"), Width = 62 };
            Grid.SetRow(bottom, 2);
            grid.Children.Add(top);
            if (middle is not null)
            {
                Grid.SetRow(middle, 1);
                middle.VerticalAlignment = VerticalAlignment.Center;
                grid.Children.Add(middle);
            }
            grid.Children.Add(bottom);
            return grid;
        }
        Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, Height = 210,
            Children =
            {
                Column("Input Histogram", _before, 140),
                Column("Input", new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { Numbers(_inWhite, null, _inBlack), _input } }, 94),
                Column("Output", new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { _output, Numbers(_outWhite, _gamma, _outBlack) } }, 94),
                Column("Output Histogram", _after, 140),
            },
        });
        var checks = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, HorizontalAlignment = HorizontalAlignment.Center };
        checks.Children.AddRange(_channels);
        Children.Add(checks);

        foreach (var box in _channels) box.IsCheckedChanged += (_, _) => Show();
        // A number half typed may put white below black. That must not move the other field.
        Watch(_inWhite, (c, v) => c with { InputWhite = (byte)v });
        Watch(_inBlack, (c, v) => c with { InputBlack = (byte)v });
        Watch(_outWhite, (c, v) => c with { OutputWhite = (byte)v });
        Watch(_outBlack, (c, v) => c with { OutputBlack = (byte)v });
        Watch(_gamma, (c, v) => c with { Gamma = v });
        _input.Dragged += (handle, v) => Change(c => handle == 0
            ? c with { InputBlack = (byte)Math.Clamp(v, 0, Math.Max(0, c.InputWhite - 1)) }
            : c with { InputWhite = (byte)Math.Clamp(v, Math.Min(255, c.InputBlack + 1), 255) });
        _output.Dragged += (handle, v) => Change(c =>
        {
            if (handle == 0) return c with { OutputBlack = (byte)v };
            if (handle == 1) return c with { OutputWhite = (byte)v };
            // The middle mark shows what becomes of middle grey.
            if (c.OutputWhite == c.OutputBlack) return c;
            var share = Math.Clamp((v - c.OutputBlack) / (double)(c.OutputWhite - c.OutputBlack), .001, .999);
            return c with { Gamma = Math.Round(Math.Clamp(Math.Log(.5) / Math.Log(share), .1, 10), 2) };
        });
        Buttons =
        [
            DialogFrame.Push("Auto", Auto),
            DialogFrame.Push("Reset", () => Change(_ => Same)),
        ];
        Show();
    }

    public event Action? Edited;
    public IEnumerable<Button> Buttons { get; }

    public AdjustmentParameters Value
    {
        get => _value;
        set
        {
            _value = (LevelsSettings)value;
            Show();
        }
    }

    private static NumericUpDown Number(decimal minimum, decimal maximum, decimal step = 1, string format = "0") =>
        new() { Minimum = minimum, Maximum = maximum, Increment = step, FormatString = format, Height = 23, Width = 62, TextAlignment = TextAlignment.Right };

    private void Watch(NumericUpDown field, Func<LevelsChannel, double, LevelsChannel> change) =>
        field.ValueChanged += (_, _) => { if (!_showing && field.Value is { } v) Change(c => change(c, (double)v)); };

    private bool Ticked(int channel) => _channels[channel].IsChecked == true;

    private void Change(Func<LevelsChannel, LevelsChannel> change)
    {
        _value = _value with
        {
            Red = Ticked(0) ? change(_value.Red) : _value.Red,
            Green = Ticked(1) ? change(_value.Green) : _value.Green,
            Blue = Ticked(2) ? change(_value.Blue) : _value.Blue,
        };
        Show();
        Edited?.Invoke();
    }

    /// <summary>Stretches each ticked color from its darkest to its lightest pixels, leaving out the outermost half percent.</summary>
    private void Auto()
    {
        static LevelsChannel Stretch(int[] counts, LevelsChannel channel)
        {
            long total = counts.Sum(c => (long)c), cut = total / 200, sum = 0;
            if (total == 0) return channel;
            var black = 0;
            while (black < 254 && (sum += counts[black]) <= cut) black++;
            var white = 255;
            sum = 0;
            while (white > black + 1 && (sum += counts[white]) <= cut) white--;
            return new LevelsChannel((byte)black, (byte)white, 1, 0, 255);
        }
        _value = _value with
        {
            Red = Ticked(0) ? Stretch(_histogram.Red, _value.Red) : _value.Red,
            Green = Ticked(1) ? Stretch(_histogram.Green, _value.Green) : _value.Green,
            Blue = Ticked(2) ? Stretch(_histogram.Blue, _value.Blue) : _value.Blue,
        };
        Show();
        Edited?.Invoke();
    }

    private void Show()
    {
        LevelsChannel[] all = [_value.Red, _value.Green, _value.Blue];
        var any = Enumerable.Range(0, 3).Any(Ticked);
        var shown = all[any ? Enumerable.Range(0, 3).First(Ticked) : 0];
        _showing = true;
        (_inWhite.Value, _inBlack.Value) = (shown.InputWhite, shown.InputBlack);
        (_outWhite.Value, _outBlack.Value, _gamma.Value) = (shown.OutputWhite, shown.OutputBlack, (decimal)shown.Gamma);
        _showing = false;
        foreach (var control in new Control[] { _inWhite, _inBlack, _outWhite, _outBlack, _gamma, _input, _output }) control.IsEnabled = any;
        _input.Values = [shown.InputBlack, shown.InputWhite];
        _output.Values =
        [
            shown.OutputBlack, shown.OutputWhite,
            shown.OutputBlack + Math.Pow(.5, 1 / shown.Gamma) * (shown.OutputWhite - shown.OutputBlack),
        ];
        int[][] counts = [_histogram.Red, _histogram.Green, _histogram.Blue];
        _after.Channels = [.. counts.Zip(all, (from, channel) =>
        {
            var table = Levels.Table(channel);
            var to = new int[256];
            for (var v = 0; v < 256; v++) to[table[v]] += from[v];
            return to;
        })];
    }

    /// <summary>The three colors as hills on their side, dark at the bottom.</summary>
    private sealed class HistogramView(bool mirrored) : Control
    {
        private static readonly Color[] Paints = [Colors.Red, Colors.Green, Colors.Blue];
        private int[][] _counts = [];

        public int[][] Channels
        {
            set
            {
                _counts = value;
                InvalidateVisual();
            }
        }

        public override void Render(DrawingContext context)
        {
            // One huge spike, such as a white background, would flatten all the rest.
            var tall = _counts.SelectMany(c => c).Where(c => c > 0).OrderDescending().Skip(6).FirstOrDefault(1);
            for (var i = 0; i < _counts.Length; i++)
            {
                var shape = new StreamGeometry();
                using (var pen = shape.Open())
                {
                    double X(int count)
                    {
                        var length = Math.Sqrt(Math.Min(1, count / (double)tall)) * (Bounds.Width - 2);
                        return mirrored ? Bounds.Width - 1 - length : 1 + length;
                    }
                    pen.BeginFigure(new Point(X(0), Bounds.Height), true);
                    for (var v = 0; v < 256; v++) pen.LineTo(new Point(X(_counts[i][v]), (1 - v / 255.0) * Bounds.Height));
                    pen.LineTo(new Point(X(0), 0));
                    pen.EndFigure(true);
                }
                var c = Paints[i];
                context.DrawGeometry(new SolidColorBrush(c, .4), new Pen(new SolidColorBrush(c, .8), 1), shape);
            }
        }
    }

    /// <summary>A strip from black up to white with marks that can be dragged.</summary>
    private sealed class LevelBar(int marks) : Control
    {
        private double[] _values = new double[marks];
        private int _held = -1;

        public event Action<int, int>? Dragged;

        public double[] Values
        {
            set
            {
                _values = value;
                InvalidateVisual();
            }
        }

        protected override Size MeasureOverride(Size available) => new(28, 0);

        private double Y(double value) => 5 + (1 - value / 255) * (Bounds.Height - 10);

        private void Drag(PointerEventArgs e)
        {
            if (_held < 0) return;
            var value = (1 - (e.GetPosition(this).Y - 5) / (Bounds.Height - 10)) * 255;
            Dragged?.Invoke(_held, (int)Math.Clamp(Math.Round(value), 0, 255));
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            var y = e.GetPosition(this).Y;
            _held = Enumerable.Range(0, _values.Length).MinBy(i => Math.Abs(Y(_values[i]) - y));
            Drag(e);
            e.Handled = true;
        }

        protected override void OnPointerMoved(PointerEventArgs e) => Drag(e);
        protected override void OnPointerReleased(PointerReleasedEventArgs e) => _held = -1;
        protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e) => _held = -1;

        public override void Render(DrawingContext context)
        {
            context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
            var strip = new Rect(7, 5, 14, Math.Max(1, Bounds.Height - 10));
            context.FillRectangle(new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Colors.White, 0), new GradientStop(Colors.Black, 1) },
            }, strip);
            var ink = Palette.Brush(this, "Ink");
            foreach (var value in _values)
            {
                var y = Y(value);
                context.DrawGeometry(ink, null, ColorDraw.Triangle(new Point(0, y - 4), new Point(0, y + 4), new Point(6, y)));
                context.DrawGeometry(ink, null, ColorDraw.Triangle(new Point(28, y - 4), new Point(28, y + 4), new Point(22, y)));
            }
        }
    }
}
