using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Palitra.Core;

using Palitra.Tools.Vector;

namespace Palitra.App;

/// <summary>The second tool bar row. It lists only the settings the active tool reads.</summary>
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
                Children = { Icons.Draw(ShapeTool.IconPath(kind), 16), new TextBlock { Text = Spaced(kind.ToString()) } },
            });
            shapes.MaxDropDownHeight = 400;
            yield return Labeled("Shape", shapes);
            yield return Labeled("Style", Words(Enum.GetValues<ShapeStyle>(), c.ShapeStyle, v => c.ShapeStyle = v));
        }
        if (tool is "shapes" or "line")
        {
            yield return Labeled("Width", Number(c.BrushSize, 1, 2000, 1, v => c.BrushSize = v));
            yield return Labeled("Dash", Words(Enum.GetValues<LineDash>(), c.LineDash, v => c.LineDash = v));
        }
        if (tool == "shapes" && c.ShapeKind == ShapeKind.RoundedRectangle)
            yield return Labeled("Corner radius", Number(c.CornerRadius, 0, 1000, 5, v => c.CornerRadius = v));
        if (tool == "line")
        {
            yield return Labeled("Curve", Words(Enum.GetValues<CurveType>(), c.CurveType, v => c.CurveType = v));
            yield return Labeled("Start cap", Words(Enum.GetValues<LineCap>(), c.StartCap, v => c.StartCap = v));
            yield return Labeled("End cap", Words(Enum.GetValues<LineCap>(), c.EndCap, v => c.EndCap = v));
        }
        if (tool == "text")
        {
            // The empty name stands for the system's default font.
            var fonts = Choice<string>(["", .. TextTool.FontFamilies], c.FontFamily, v => c.FontFamily = v);
            fonts.ItemTemplate = new FuncDataTemplate<string>((name, _) =>
                new TextBlock { Text = string.IsNullOrEmpty(name) ? "Default" : name });
            fonts.MaxDropDownHeight = 400;
            yield return Labeled("Font", fonts);
            yield return Labeled("Size", Number(c.FontSize, 1, 2000, 1, v => c.FontSize = v));
            yield return Check("Bold", c.Bold, v => c.Bold = v);
            yield return Check("Italic", c.Italic, v => c.Italic = v);
            yield return Check("Underline", c.Underline, v => c.Underline = v);
            yield return Check("Strikeout", c.Strikeout, v => c.Strikeout = v);
            yield return Labeled("Align", Words(Enum.GetValues<TextAlign>(), c.TextAlign, v => c.TextAlign = v));
        }
        if (tool == "gradient")
        {
            yield return Labeled("Shape", Words(Enum.GetValues<GradientShape>(), c.GradientShape, v => c.GradientShape = v));
            yield return Labeled("Repeat", Words(Enum.GetValues<GradientRepeat>(), c.GradientRepeat, v => c.GradientRepeat = v));
            yield return Labeled("Channel", Words(Enum.GetValues<GradientChannel>(), c.GradientChannel, v => c.GradientChannel = v));
        }
        if (tipped)
        {
            yield return Labeled("Width", Number(c.BrushSize, 1, 2000, 1, v => c.BrushSize = v));
            yield return Labeled("Hardness %", Number(c.Hardness * 100, 0, 100, 5, v => c.Hardness = v / 100));
            if (painting)
                yield return Labeled("Spacing %", Number(c.Spacing * 100, 1, 500, 5, v => c.Spacing = v / 100));
            yield return Labeled("Tip", Choice(Enum.GetValues<BrushTip>(), c.BrushTip, v => c.BrushTip = v));
            yield return Check("Smooth path", c.SmoothPath, v => c.SmoothPath = v);
            yield return Check("Pen pressure", c.PressureChangesSize, v => c.PressureChangesSize = v);
        }
        if (selecting)
        {
            yield return Labeled("Mode", Choice(Enum.GetValues<CombineMode>(), c.CombineMode, v => c.CombineMode = v));
            yield return Check("Smooth edges", c.SelectionAntialias, v => c.SelectionAntialias = v);
        }
        if (tool == "move-pixels")
            yield return Labeled("Resampling", Choice(Enum.GetValues<Resampling>(), c.MoveResampling, v => c.MoveResampling = v));
        if (tool == "select-rectangle")
        {
            yield return Labeled("Shape", Choice(Enum.GetValues<RectangleSizing>(), c.RectangleSizing, v =>
            {
                c.RectangleSizing = v;
                rebuild();
            }));
            if (c.RectangleSizing != RectangleSizing.Free)
            {
                yield return Labeled("W", Number(c.RectangleWidth, 0.01, 65535, 1, v => c.RectangleWidth = v));
                yield return Labeled("H", Number(c.RectangleHeight, 0.01, 65535, 1, v => c.RectangleHeight = v));
            }
        }
        if (matching)
        {
            yield return Labeled("Tolerance %", Number(c.Tolerance, 0, 100, 5, v => c.Tolerance = (int)v));
            yield return Labeled("Area", Choice(Enum.GetValues<FloodMode>(), c.FloodMode, v => c.FloodMode = v));
            yield return Labeled("Alpha", Choice(Enum.GetValues<ToleranceAlpha>(), c.ToleranceAlpha, v => c.ToleranceAlpha = v));
        }
        if (matching || tool == "color-picker")
            yield return Labeled("Sample", Choice(Enum.GetValues<SampleSource>(), c.SampleSource, v => c.SampleSource = v));
        if (tool == "color-picker")
        {
            yield return Labeled("Size", Choice([1, 3, 5, 11, 31, 51], c.PickerSampleSize, v => c.PickerSampleSize = v));
            yield return Labeled("After picking", Choice(Enum.GetValues<AfterPick>(), c.AfterPick, v => c.AfterPick = v));
        }
        if (tool == "recolor")
        {
            yield return Labeled("Tolerance %", Number(c.Tolerance, 0, 100, 5, v => c.Tolerance = (int)v));
            yield return Labeled("Alpha", Choice(Enum.GetValues<ToleranceAlpha>(), c.ToleranceAlpha, v => c.ToleranceAlpha = v));
            yield return Labeled("Sampling", Words(Enum.GetValues<RecolorSampling>(), c.RecolorSampling, v => c.RecolorSampling = v));
        }
        if (tipped || tool is "fill" or "shapes" or "line" or "text")
            yield return Check("Antialias", c.Antialias, v => c.Antialias = v);
        if (tool is "brush" or "pencil" or "fill" or "shapes" or "line" or "gradient" or "clone-stamp" or "text")
        {
            object[] modes = ["Overwrite", .. Enum.GetValues<BlendMode>().Cast<object>()];
            yield return Labeled("Blend", Choice(modes, c.Overwrite ? "Overwrite" : c.BlendMode, v =>
            {
                c.Overwrite = v is "Overwrite";
                if (v is BlendMode mode) c.BlendMode = mode;
            }));
        }
    }

    private static Control Labeled(string label, Control field) => new StackPanel
    {
        Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(0, 0, 12, 0),
        Children = { new TextBlock { Text = label, FontSize = 12, VerticalAlignment = VerticalAlignment.Center }, field },
    };

    private static NumericUpDown Number(double value, double min, double max, double step, Action<double> set)
    {
        var box = new NumericUpDown
        {
            Value = (decimal)value, Minimum = (decimal)min, Maximum = (decimal)max, Increment = (decimal)step,
            Width = 120, FontSize = 12, FormatString = "0.##", Tag = "number",
        };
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
        var box = new ComboBox { ItemsSource = items, SelectedItem = selected, FontSize = 12, Focusable = false };
        box.SelectionChanged += (_, _) => { if (box.SelectedItem is T value) set(value); };
        return box;
    }

    private static Control Check(string label, bool value, Action<bool> set)
    {
        var box = new CheckBox { Content = label, IsChecked = value, FontSize = 12, Focusable = false, Margin = new Thickness(0, 0, 12, 0) };
        box.IsCheckedChanged += (_, _) => set(box.IsChecked == true);
        return box;
    }
}
