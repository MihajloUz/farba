using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Palitra.Core;

namespace Palitra.App;

/// <summary>
/// The body of the Colors window: the two colors, a wheel and the palette, and after "More" the
/// numbers for red, green, blue, hue, saturation, value and opacity.
/// </summary>
public sealed class ColorsView : Canvas
{
    private static readonly Size Small = new(208, 222), Large = new(386, 272);
    private static readonly Bgra Black = new(0, 0, 0, 255), White = new(255, 255, 255, 255);

    private readonly ColorSlots _slots;
    private readonly string? _paletteFile;
    private readonly ColorWheel _wheel = new();
    private readonly PaletteStrip _strip = new();
    private readonly Canvas _more = new() { IsVisible = false };
    private readonly Button _size;
    private readonly List<Control> _previews = [];
    private readonly NumberBox[] _numbers = new NumberBox[7];
    private readonly GradientBar[] _bars = new GradientBar[7];
    private readonly TextBox _hex = NumberBox.Field("Hex", 7);
    private bool _secondaryActive;
    private bool? _adding;
    private bool _syncing;
    private bool _typingHex;

    public ColorsView(ToolContext context, string? settingsFolder = null)
    {
        _slots = new ColorSlots(context);
        _paletteFile = settingsFolder is null ? null : Path.Combine(settingsFolder, "palette.txt");
        LoadPalette();
        (PickOpen, PickSave) = (AskOpen, AskSave);

        // The primary square lies over the secondary one, so it is added last.
        Put(Square(secondary: true), 24, 29);
        Put(Square(secondary: false), 8, 13);
        Put(new Glyph("swap", "Swap colors (X)", 14, 14, DrawSwap, _ => { _slots.Swap(); Refresh(); }), 48, 13);
        Put(new Glyph("reset", "Black and white", 15, 15, DrawReset, _ =>
        {
            context.Primary = Black;
            context.Secondary = White;
            Refresh();
        }), 8, 50);

        _size = new Button
        {
            Name = "more", Width = 74, Height = 21, MinHeight = 0, Padding = default, FontSize = 12, Focusable = false,
            HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center,
            Content = "More >>", CornerRadius = default,
        };
        _size.Click += (_, _) => Expanded = !Expanded;
        Put(_size, 127, 13);

        _wheel.Current = other => _slots.Hsv(_secondaryActive != other);
        _wheel.Picked += (hsv, other) => { _slots.SetHsv(_secondaryActive != other, hsv); Refresh(); };
        Put(_wheel, 56, 40);

        var add = new Glyph("add", "Add to palette: click here, then a cell. A right click takes the secondary color.",
            17, 17, DrawAdd, button =>
            {
                var secondary = button == MouseButton.Right;
                _adding = _adding == secondary ? null : secondary;
                Refresh();
            });
        _previews.Add(add);
        Put(add, 8, 168);
        var menu = new Glyph("menu", "Palettes", 26, 17, DrawMenu, _ => { });
        menu.PointerPressed += (_, _) => Menu().ShowAt(menu);
        Put(menu, 30, 168);

        _strip.Picked += OnCell;
        Put(_strip, 8, 192);

        BuildMore();
        Put(_more, 0, 0);

        Size = Small;
        context.ColorsChanged += Refresh;
        Refresh();
    }

    /// <summary>Asks for a palette file to open or to write. Null means the user gave up.</summary>
    public Func<Task<string?>> PickOpen { get; set; }
    public Func<Task<string?>> PickSave { get; set; }
    /// <summary>A palette could not be read or written.</summary>
    public event Action<string>? Failed;

    public bool Expanded
    {
        get => _more.IsVisible;
        set
        {
            _more.IsVisible = value;
            _size.Content = value ? "<< Less" : "More >>";
            _strip.Rows = value ? ColorPalette.Count / ColorPalette.Columns : 2;
            Size = value ? Large : Small;
        }
    }

    private Size Size
    {
        set => (Width, Height) = (value.Width, value.Height);
    }

    private void Put(Control control, double x, double y) => Put(this, control, x, y);

    private static void Put(Canvas on, Control control, double x, double y)
    {
        SetLeft(control, x);
        SetTop(control, y);
        on.Children.Add(control);
    }

    private Glyph Square(bool secondary)
    {
        var square = new Glyph(secondary ? "secondary" : "primary", secondary ? "Secondary color" : "Primary color",
            32, 32, (context, _) =>
            {
                var area = new Rect(0, 0, 32, 32);
                var color = _slots.Color(secondary);
                context.FillRectangle(Brushes.White, area);
                context.DrawRectangle(null, new Pen(Brushes.Black, 1), area.Deflate(.5));
                if (color.A < 255) ColorDraw.Checker(context, area.Deflate(3), 6);
                context.FillRectangle(new SolidColorBrush(ColorDraw.Of(color)), area.Deflate(3));
                if (_secondaryActive != secondary) return;
                // A notch marks the color that the wheel and the numbers change.
                context.DrawGeometry(Brushes.White, new Pen(Brushes.Black, 1),
                    ColorDraw.Triangle(new Point(11, 31.5), new Point(16, 25.5), new Point(21, 31.5)));
            }, _ => { _secondaryActive = secondary; Refresh(); });
        _previews.Add(square);
        return square;
    }

    private static void DrawSwap(DrawingContext context, Glyph glyph)
    {
        var pen = new Pen(Brush.Parse("#4C8FCB"), 1.2);
        context.DrawLine(pen, new Point(3, 3), new Point(9.5, 3));
        context.DrawLine(pen, new Point(9.5, 3), new Point(9.5, 10));
        context.DrawGeometry(pen.Brush, null, ColorDraw.Triangle(new Point(1, 3), new Point(4, .5), new Point(4, 5.5)));
        context.DrawGeometry(pen.Brush, null, ColorDraw.Triangle(new Point(9.5, 12), new Point(7, 9), new Point(12, 9)));
    }

    private static void DrawReset(DrawingContext context, Glyph glyph)
    {
        var edge = new Pen(Palette.Brush(glyph, "Ink"), 1);
        context.DrawRectangle(Brushes.White, edge, new Rect(5.5, 5.5, 8, 8));
        context.DrawRectangle(Brushes.Black, new Pen(Brushes.White, 1), new Rect(.5, .5, 8, 8));
    }

    private void DrawAdd(DrawingContext context, Glyph glyph)
    {
        var color = ColorDraw.Of(_slots.Color(_adding ?? _secondaryActive));
        var edge = new Pen(Palette.Brush(glyph, _adding is null ? "Line" : "Accent"), _adding is null ? 1 : 2);
        context.DrawRectangle(new SolidColorBrush(color), edge, new Rect(1, 1, 14, 14));
        context.FillRectangle(Brushes.White, new Rect(8, 8, 9, 9));
        context.FillRectangle(Brushes.Green, new Rect(11.5, 9, 2, 7));
        context.FillRectangle(Brushes.Green, new Rect(9, 11.5, 7, 2));
    }

    private static void DrawMenu(DrawingContext context, Glyph glyph)
    {
        context.DrawRectangle(Brushes.White, new Pen(Palette.Brush(glyph, "Muted"), 1), new Rect(.5, 1.5, 15, 15));
        string[] cells = ["#D9675C", "#9A56A3", "#6B62B5", "#EB9344", "#F3F3F3", "#5F8FE6", "#F4C649", "#86BC62", "#4B9B84"];
        for (var i = 0; i < cells.Length; i++)
            context.FillRectangle(Brush.Parse(cells[i]), new Rect(2 + i % 3 * 4, 3 + i / 3 * 4, 4, 4));
        context.DrawGeometry(Palette.Brush(glyph, "Ink"), null,
            ColorDraw.Triangle(new Point(19, 7), new Point(25, 7), new Point(22, 10)));
    }

    private void BuildMore()
    {
        Header("RGB", 12);
        Header("HSV", 127);
        Header("Opacity - Alpha", 218);

        string[] names = ["R", "G", "B", "H", "S", "V", "A"];
        int[] maxima = [255, 255, 255, 360, 100, 100, 255];
        double[] rows = [40, 64, 88, 155, 178, 202, 247];
        for (var i = 0; i < names.Length; i++)
        {
            var index = i;
            var alpha = names[i] == "A";
            if (!alpha) Label(names[i] + ":", rows[i]);
            _bars[i] = new GradientBar("bar" + names[i], maxima[i], alpha ? 97 : 68, alpha);
            _bars[i].Picked += value => Change(index, value);
            Put(_more, _bars[i], alpha ? 217 : 246, rows[i] - 7);
            _numbers[i] = new NumberBox(names[i], maxima[i]);
            _numbers[i].Changed += value => Change(index, value);
            Put(_more, _numbers[i], 320, rows[i] - 10);
        }

        Label("Hex:", 112);
        _hex.Width = 57;
        _hex.Height = 20;
        _hex.BorderThickness = new Thickness(1);
        _hex.TextAlignment = TextAlignment.Right;
        _hex.PropertyChanged += (_, e) =>
        {
            if (e.Property != TextBox.TextProperty || _syncing) return;
            var digits = _hex.Text?.TrimStart('#') ?? "";
            if (digits.Length != 6 || !Color.TryParse("#" + digits, out var c)) return;
            _typingHex = true;
            _slots.Set(_secondaryActive, new Bgra(c.B, c.G, c.R, _slots.Color(_secondaryActive).A));
            Refresh();
            _typingHex = false;
        };
        _hex.LostFocus += (_, _) => Refresh();
        Put(_more, _hex, 320, 102);
    }

    private void Header(string text, double y)
    {
        var line = new Border { Height = 1, Margin = new Thickness(4, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center }
            .Paint(Border.BackgroundProperty, "Line");
        var title = new TextBlock { Text = text, FontSize = 12 };
        DockPanel.SetDock(title, Dock.Left);
        Put(_more, new DockPanel { Width = 160, Height = 17, Children = { title, line } }, 217, y);
    }

    private void Label(string text, double middle) =>
        Put(_more, new TextBlock { Text = text, FontSize = 12 }, 219, middle - 9);

    /// <summary>One of the seven numbers changed: R, G, B, H, S, V or A.</summary>
    private void Change(int index, int value)
    {
        var color = _slots.Color(_secondaryActive);
        var hsv = _slots.Hsv(_secondaryActive);
        var b = (byte)value;
        switch (index)
        {
            case 0: _slots.Set(_secondaryActive, new Bgra(color.B, color.G, b, color.A)); break;
            case 1: _slots.Set(_secondaryActive, new Bgra(color.B, b, color.R, color.A)); break;
            case 2: _slots.Set(_secondaryActive, new Bgra(b, color.G, color.R, color.A)); break;
            case 3: _slots.SetHsv(_secondaryActive, new HsvColor(1, value % 360, hsv.S, hsv.V)); break;
            case 4: _slots.SetHsv(_secondaryActive, new HsvColor(1, hsv.H, value / 100.0, hsv.V)); break;
            case 5: _slots.SetHsv(_secondaryActive, new HsvColor(1, hsv.H, hsv.S, value / 100.0)); break;
            default: _slots.Set(_secondaryActive, new Bgra(color.B, color.G, color.R, b)); break;
        }
        Refresh();
    }

    /// <summary>Makes the wheel and the numbers change the other color.</summary>
    public void SwitchActive()
    {
        _secondaryActive = !_secondaryActive;
        Refresh();
    }

    public void Refresh()
    {
        var color = _slots.Color(_secondaryActive);
        var hsv = _slots.Hsv(_secondaryActive);
        _wheel.Marked = hsv;
        foreach (var preview in _previews) preview.InvalidateVisual();

        _syncing = true;
        int[] values =
        [
            color.R, color.G, color.B,
            (int)Math.Round(hsv.H), (int)Math.Round(hsv.S * 100), (int)Math.Round(hsv.V * 100), color.A,
        ];
        for (var i = 0; i < values.Length; i++) _numbers[i].Show(values[i]);
        if (!_typingHex) _hex.Text = $"{color.R:X2}{color.G:X2}{color.B:X2}";
        _syncing = false;

        Color Rgb(int r, int g, int b) => Color.FromRgb((byte)r, (byte)g, (byte)b);
        Color Of(double h, double s, double v) => new HsvColor(1, h, s, v).ToRgb();
        _bars[0].Show(values[0], Rgb(0, color.G, color.B), Rgb(255, color.G, color.B));
        _bars[1].Show(values[1], Rgb(color.R, 0, color.B), Rgb(color.R, 255, color.B));
        _bars[2].Show(values[2], Rgb(color.R, color.G, 0), Rgb(color.R, color.G, 255));
        _bars[3].Show(values[3], [.. Enumerable.Range(0, 7).Select(i => Of(i * 60 % 360, 1, 1))]);
        _bars[4].Show(values[4], Of(hsv.H, 0, hsv.V), Of(hsv.H, 1, hsv.V));
        _bars[5].Show(values[5], Of(hsv.H, hsv.S, 0), Of(hsv.H, hsv.S, 1));
        _bars[6].Show(values[6], Color.FromArgb(0, color.R, color.G, color.B), Rgb(color.R, color.G, color.B));
    }

    private void OnCell(int index, MouseButton button)
    {
        if (_adding is { } secondary)
        {
            _strip.Colors[index] = _slots.Color(secondary);
            _adding = null;
            StorePalette();
            _strip.InvalidateVisual();
        }
        else _slots.Set(_secondaryActive != (button == MouseButton.Right), _strip.Colors[index]);
        Refresh();
    }

    private MenuFlyout Menu()
    {
        MenuItem Item(string header, Action click)
        {
            var item = new MenuItem { Header = header };
            item.Click += (_, _) => click();
            return item;
        }

        return new MenuFlyout
        {
            Items =
            {
                Item("Open palette…", async () => await OpenPalette()),
                Item("Save palette as…", async () => await SavePalette()),
                Item("Reset to default palette", ResetPalette),
            },
        };
    }

    public void ResetPalette()
    {
        _strip.Colors = ColorPalette.Default();
        _strip.InvalidateVisual();
        StorePalette();
    }

    public async Task OpenPalette()
    {
        try
        {
            if (await PickOpen() is not { } path) return;
            if (Read(path) is not { } colors)
            {
                Failed?.Invoke($"{Path.GetFileName(path)} is not a palette file.");
                return;
            }
            _strip.Colors = colors;
            _strip.InvalidateVisual();
            StorePalette();
        }
        catch (Exception e)
        {
            Failed?.Invoke($"The palette could not be opened. {e.Message}");
        }
    }

    public async Task SavePalette()
    {
        try
        {
            if (await PickSave() is not { } path) return;
            File.WriteAllText(path, ColorPalette.Format(_strip.Colors));
        }
        catch (Exception e)
        {
            Failed?.Invoke($"The palette could not be saved. {e.Message}");
        }
    }

    /// <summary>A palette is a few kilobytes; anything large was picked by mistake.</summary>
    private static Bgra[]? Read(string path) =>
        new FileInfo(path).Length > 100_000 ? null : ColorPalette.Parse(File.ReadAllText(path));

    private void LoadPalette()
    {
        try
        {
            if (_paletteFile is not null && File.Exists(_paletteFile) && Read(_paletteFile) is { } colors)
                _strip.Colors = colors;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The default palette will do.
        }
    }

    private void StorePalette()
    {
        if (_paletteFile is null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_paletteFile)!);
            File.WriteAllText(_paletteFile, ColorPalette.Format(_strip.Colors));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Failed?.Invoke($"The palette could not be kept. {e.Message}");
        }
    }

    private static readonly FilePickerFileType PaletteFiles = new("Palette") { Patterns = ["*.txt"] };

    private async Task<string?> AskOpen()
    {
        if (TopLevel.GetTopLevel(this) is not { } window) return null;
        var picked = await window.StorageProvider.OpenFilePickerAsync(
            new FilePickerOpenOptions { Title = "Open palette", FileTypeFilter = [PaletteFiles] });
        return picked.Count > 0 ? picked[0].TryGetLocalPath() : null;
    }

    private async Task<string?> AskSave()
    {
        if (TopLevel.GetTopLevel(this) is not { } window) return null;
        var picked = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save palette", DefaultExtension = "txt", FileTypeChoices = [PaletteFiles],
        });
        return picked?.TryGetLocalPath();
    }
}
