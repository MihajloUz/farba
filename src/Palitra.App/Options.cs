using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Palitra.Core;

using Palitra.Tools.Vector;

namespace Palitra.App;

/// <summary>The tool options row. It lists only the settings the active tool reads.</summary>
internal static class ToolOptions
{
    public static IEnumerable<Control> For(string tool, ToolContext c, Action rebuild)
    {
        bool painting = tool is "brush" or "eraser";
        // Tools that paint with the brush tip.
        bool tipped = painting || tool is "clone-stamp" or "recolor";
        bool selecting = tool is "select-rectangle" or "select-ellipse" or "select-lasso" or "magic-wand";
        bool matching = tool is "fill" or "magic-wand";

        if (tool == "shapes")
        {
            var shapes = Choice(Enum.GetValues<ShapeKind>(), c.ShapeKind, v =>
            {
                c.ShapeKind = v;
                rebuild();
            });
            shapes.ItemTemplate = new FuncDataTemplate<ShapeKind>((kind, _) => new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 6,
                Children = { Icons.Draw(ShapeTool.IconPath(kind)), new TextBlock { Text = Spaced(kind.ToString()) } },
            });
            shapes.Classes.Add("flat");
            yield return Bare("Shape", shapes);
            yield return Bare("Style", Flat(Words(Enum.GetValues<ShapeStyle>(), c.ShapeStyle, v => c.ShapeStyle = v)));
            yield return Bar();
        }
        if (tool is "shapes" or "line")
        {
            yield return Stepped("Brush width", c.BrushSize, 1, 2000, 1, v => c.BrushSize = v, Sizes);
            var dash = Flat(Choice(Enum.GetValues<LineDash>(), c.LineDash, v => c.LineDash = v));
            dash.ItemTemplate = new FuncDataTemplate<LineDash>((value, _) => DashPicture(value, named: true));
            dash.SelectionBoxItemTemplate = new FuncDataTemplate<LineDash>((value, _) => DashPicture(value, named: false));
            if (tool == "shapes") yield return Labeled("Dash style", dash);
            else
            {
                yield return Labeled("Style", Flat(Words(Enum.GetValues<LineCap>(), c.StartCap, v => c.StartCap = v)));
                yield return Bare("Dash", dash);
                yield return Bare("End", Flat(Words(Enum.GetValues<LineCap>(), c.EndCap, v => c.EndCap = v)));
                yield return Bar();
                yield return Bare("Curve", Flat(Words(Enum.GetValues<CurveType>(), c.CurveType, v => c.CurveType = v)));
            }
        }
        if (tool == "shapes" && c.ShapeKind == ShapeKind.RoundedRectangle)
            yield return Stepped("Corner size", c.CornerRadius, 0, 1000, 5, v => c.CornerRadius = v);
        if (tool == "text")
        {
            // The empty name stands for the system's default font.
            var fonts = Choice<string>(["", .. TextTool.FontFamilies], c.FontFamily, v => c.FontFamily = v);
            fonts.ItemTemplate = new FuncDataTemplate<string>((name, _) =>
                new TextBlock { Text = string.IsNullOrEmpty(name) ? "Default" : name });
            fonts.Width = 160;
            yield return Labeled("Font", fonts);
            yield return Bare("Size", Sized(Number(c.FontSize, 1, 2000, 1, v => c.FontSize = v), FontSizes));
            yield return Bar();
            yield return Check("Bold", "bold", c.Bold, v => c.Bold = v);
            yield return Check("Italic", "italic", c.Italic, v => c.Italic = v);
            yield return Check("Underline", "underline", c.Underline, v => c.Underline = v);
            yield return Check("Strikeout", "strikeout", c.Strikeout, v => c.Strikeout = v);
            yield return Bar();
            yield return Pictures("Align", Enum.GetValues<TextAlign>(), v => "align-" + v.ToString().ToLowerInvariant(),
                c.TextAlign, v => c.TextAlign = v);
        }
        if (tool == "gradient")
        {
            yield return Labeled("Shape", Flat(Words(Enum.GetValues<GradientShape>(), c.GradientShape, v => c.GradientShape = v)));
            yield return Labeled("Repeat", Flat(Words(Enum.GetValues<GradientRepeat>(), c.GradientRepeat, v => c.GradientRepeat = v)));
            yield return Labeled("Channel", Flat(Words(Enum.GetValues<GradientChannel>(), c.GradientChannel, v => c.GradientChannel = v)));
        }
        if (tipped)
        {
            yield return Stepped("Brush size", c.BrushSize, 1, 2000, 1, v => c.BrushSize = v, Sizes);
            yield return Percent("Hardness", c.Hardness * 100, 0, 100, v => c.Hardness = v / 100, tool == "recolor" ? 80 : 110);
            // The setting goes up to 500 %, but the bar is of most use for close spacing.
            if (painting)
                yield return Percent("Spacing", c.Spacing * 100, 1, Math.Max(200, c.Spacing * 100), v => c.Spacing = v / 100);
            yield return Bare("Tip", Flat(Choice(Enum.GetValues<BrushTip>(), c.BrushTip, v => c.BrushTip = v)));
            yield return Bar();
            yield return Check("Pen pressure", "pressure", c.PressureChangesSize, v => c.PressureChangesSize = v);
            yield return Check("Smooth path", "smooth-path", c.SmoothPath, v => c.SmoothPath = v);
        }
        if (selecting)
            yield return Pictures("Mode", Enum.GetValues<CombineMode>(), v => "mode-" + v.ToString().ToLowerInvariant(),
                c.CombineMode, v => c.CombineMode = v);
        if (tool == "move-pixels")
            yield return Labeled("Sampling", Flat(Words(Enum.GetValues<Resampling>(), c.MoveResampling, v => c.MoveResampling = v)));
        if (tool == "select-rectangle")
        {
            yield return Bar();
            yield return Bare("Shape", Flat(Words(Enum.GetValues<RectangleSizing>(), c.RectangleSizing, v =>
            {
                c.RectangleSizing = v;
                rebuild();
            })));
            if (c.RectangleSizing != RectangleSizing.Free)
            {
                yield return Labeled("Width", Boxed(Number(c.RectangleWidth, 0.01, 65535, 1, v => c.RectangleWidth = v)));
                yield return Labeled("Height", Boxed(Number(c.RectangleHeight, 0.01, 65535, 1, v => c.RectangleHeight = v)));
            }
        }
        if (matching)
        {
            if (tool == "magic-wand") yield return Bar();
            yield return Labeled("Flood mode", Flat(Choice(Enum.GetValues<FloodMode>(), c.FloodMode, v => c.FloodMode = v)));
        }
        if (matching || tool == "recolor")
        {
            yield return Percent("Tolerance", c.Tolerance, 0, 100, v => c.Tolerance = (int)v, tool == "recolor" ? 80 : 110);
            yield return Bare("Alpha", Flat(Words(Enum.GetValues<ToleranceAlpha>(), c.ToleranceAlpha, v => c.ToleranceAlpha = v)));
        }
        if (matching || tool == "color-picker")
            yield return Labeled("Sampling", Flat(Choice(Enum.GetValues<SampleSource>(), c.SampleSource, v => c.SampleSource = v)));
        if (tool == "color-picker")
        {
            int[] sizes = [1, 3, 5, 11, 31, 51];
            var size = Flat(Choice(sizes, c.PickerSampleSize, v => c.PickerSampleSize = v));
            size.ItemTemplate = new FuncDataTemplate<int>((n, _) =>
                new TextBlock { Text = n == 1 ? "Single pixel" : $"{n} x {n} pixels" });
            yield return Bare("Size", size);
            yield return Labeled("After click", Flat(Words(Enum.GetValues<AfterPick>(), c.AfterPick, v => c.AfterPick = v)));
        }
        if (tool == "recolor")
            yield return Bare("Sampling", Flat(Words(Enum.GetValues<RecolorSampling>(), c.RecolorSampling, v => c.RecolorSampling = v)));

        bool smooth = tipped || tool is "fill" or "shapes" or "line" or "text";
        bool blends = tool is "brush" or "pencil" or "fill" or "shapes" or "line" or "gradient" or "clone-stamp" or "text";
        if ((smooth || blends || selecting) && tool != "pencil") yield return Bar();
        if (selecting) yield return Check("Smooth edges", "antialias", c.SelectionAntialias, v => c.SelectionAntialias = v);
        if (smooth) yield return Check("Antialias", "antialias", c.Antialias, v => c.Antialias = v);
        if (blends)
        {
            object[] modes = ["Overwrite", .. Enum.GetValues<BlendMode>().Cast<object>()];
            var blend = Flat(Choice(modes, c.Overwrite ? "Overwrite" : c.BlendMode, v =>
            {
                c.Overwrite = v is "Overwrite";
                if (v is BlendMode mode) c.BlendMode = mode;
            }));
            blend.ItemTemplate = new FuncDataTemplate<object>((v, _) => new TextBlock { Text = Spaced(v?.ToString() ?? "") });
            blend.SelectionBoxItemTemplate = new FuncDataTemplate<object>((v, _) => new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 3,
                Children = { Icons.Create("blend"), new TextBlock { Text = Spaced(v?.ToString() ?? ""), VerticalAlignment = VerticalAlignment.Center } },
            });
            yield return Bare("Blend", blend);
        }
    }

    private static readonly double[] Sizes = [1, 2, 3, 4, 5, 6, 8, 10, 12, 15, 20, 25, 30, 40, 50, 75, 100, 150, 200, 300, 500];
    private static readonly double[] FontSizes = [8, 9, 10, 11, 12, 14, 16, 18, 20, 24, 28, 36, 48, 72, 96, 144];

    /// <summary>Every setting carries its name in Tag; the lines between groups have none.</summary>
    private static T Bare<T>(string name, T field) where T : Control
    {
        field.Tag = name;
        field.Margin = new Thickness(0, 0, 4, 0);
        ToolTip.SetTip(field, name);
        return field;
    }

    public static Control Bar() => new Border { Width = 1, Height = 17, Margin = new Thickness(5, 0) }
        .Paint(Border.BackgroundProperty, "Divider");

    private static Control Labeled(string label, params Control[] fields)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 3, Margin = new Thickness(3, 0, 8, 0), Tag = label,
            Children = { new TextBlock { Text = label + ":", VerticalAlignment = VerticalAlignment.Center } },
        };
        row.Children.AddRange(fields);
        return row;
    }

    private static Control Stepped(string label, double value, double min, double max, double step, Action<double> set,
        double[]? presets = null)
    {
        var box = Number(value, min, max, step, set);
        void By(double by) => box.Value = Math.Clamp((box.Value ?? 0) + (decimal)by, box.Minimum, box.Maximum);
        return Labeled(label, Icons.Button("minus", "Smaller", () => By(-step), 14),
            presets is null ? Boxed(box) : Sized(box, presets), Icons.Button("plus", "Larger", () => By(step), 14));
    }

    /// <summary>A number box with a list of usual sizes behind an arrow.</summary>
    private static Control Sized(NumericUpDown box, double[] presets)
    {
        var arrow = new Button
        {
            Classes = { "flat" }, Focusable = false, Width = 16, Height = 20, Padding = default,
            Content = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M0,0L4,4L8,0"), StrokeThickness = 1 }
                .Paint(Avalonia.Controls.Shapes.Shape.StrokeProperty, "Ink"),
        };
        arrow.Click += (_, _) =>
        {
            var menu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedRight };
            foreach (var size in presets)
            {
                var item = new MenuItem { Header = size.ToString("0") };
                item.Click += (_, _) => box.Value = (decimal)size;
                menu.Items.Add(item);
            }
            menu.ShowAt(arrow);
        };
        return Boxed(box, arrow);
    }

    private static Control Boxed(params Control[] parts)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.AddRange(parts);
        return new Border { Child = row, BorderThickness = new Thickness(1), Height = 22 }
            .Paint(Border.BorderBrushProperty, "FieldLine").Paint(Border.BackgroundProperty, "Field");
    }

    private static Control Percent(string label, double value, double min, double max, Action<double> set, double width = 110)
    {
        var bar = new PercentBar(value, min, max) { Width = width };
        bar.Changed += set;
        return Labeled(label, Icons.Button("minus", "Less", () => bar.Set(bar.Value - 5), 14), bar,
            Icons.Button("plus", "More", () => bar.Set(bar.Value + 5), 14));
    }

    /// <summary>One choice out of a few, each shown as a picture.</summary>
    private static Control Pictures<T>(string name, T[] items, Func<T, string> icon, T selected, Action<T> set) where T : struct, Enum
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Tag = name };
        foreach (var item in items)
        {
            var button = new ToggleButton
                { Content = Icons.Create(icon(item)), IsChecked = item.Equals(selected), Focusable = false };
            ToolTip.SetTip(button, item.ToString());
            button.Click += (_, _) =>
            {
                foreach (var other in row.Children.OfType<ToggleButton>()) other.IsChecked = other == button;
                set(item);
            };
            row.Children.Add(button);
        }
        return row;
    }

    private static Control DashPicture(LineDash dash, bool named)
    {
        double[] pattern = dash switch
        {
            LineDash.Dash => [2.5, 1], LineDash.Dot => [1, 1], LineDash.DashDot => [2.5, 1, 1, 1],
            LineDash.DashDotDot => [2.5, 1, 1, 1, 1, 1], _ => [],
        };
        var line = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse("M0,8H30"), Width = 30, Height = 16, Stroke = Brush.Parse("#3C7FBD"), StrokeThickness = 4,
        };
        if (pattern.Length > 0) line.StrokeDashArray = [.. pattern];
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { line } };
        if (named) row.Children.Add(new TextBlock { Text = Spaced(dash.ToString()), VerticalAlignment = VerticalAlignment.Center });
        return row;
    }

    private static ComboBox Flat(ComboBox box)
    {
        box.Classes.Add("flat");
        return box;
    }

    private static NumericUpDown Number(double value, double min, double max, double step, Action<double> set)
    {
        var box = new NumericUpDown
        {
            Value = (decimal)value, Minimum = (decimal)min, Maximum = (decimal)max, Increment = (decimal)step,
            Width = 50, FormatString = "0.##", Tag = "number",
        };
        box[!Avalonia.StyledElement.ThemeProperty] = new DynamicResourceExtension("BareNumber");
        box.ValueChanged += (_, e) => { if (e.NewValue is { } v) set((double)v); };
        return box;
    }

    /// <summary>A choice that shows names like FivePointStar as "Five point star".</summary>
    private static ComboBox Words<T>(IReadOnlyList<T> items, T selected, Action<T> set) where T : struct, Enum
    {
        var box = Choice(items, selected, set);
        box.ItemTemplate = new FuncDataTemplate<T>((value, _) => new TextBlock { Text = Spaced(value.ToString()) });
        return box;
    }

    private static string Spaced(string name) => string.Concat(name.Select((letter, at) =>
        at > 0 && char.IsUpper(letter) ? " " + char.ToLowerInvariant(letter) : letter.ToString()));

    private static ComboBox Choice<T>(IReadOnlyList<T> items, T selected, Action<T> set)
    {
        var box = new ComboBox { ItemsSource = items, SelectedItem = selected, Focusable = false };
        box.SelectionChanged += (_, _) => { if (box.SelectedItem is T value) set(value); };
        return box;
    }

    private static Control Check(string name, string icon, bool value, Action<bool> set)
    {
        var box = new CheckBox { Content = Icons.Create(icon), IsChecked = value, Focusable = false, Tag = name };
        box[!Avalonia.StyledElement.ThemeProperty] = new DynamicResourceExtension("IconCheck");
        ToolTip.SetTip(box, name);
        box.IsCheckedChanged += (_, _) => set(box.IsChecked == true);
        return box;
    }
}
