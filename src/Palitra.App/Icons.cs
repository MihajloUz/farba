using System.Globalization;
using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Platform;
using Path = Avalonia.Controls.Shapes.Path;

namespace Palitra.App;

/// <summary>Loads the color icons in Assets/icons. Each file holds plain SVG paths on a 16 by 16 square.</summary>
public static class Icons
{
    private sealed record Part(Geometry Data, string Fill, string Stroke, double Width, double[] Dash);

    private static readonly Dictionary<string, Part[]> Loaded = [];

    private static Part[] Load(string name)
    {
        if (Loaded.TryGetValue(name, out var parts)) return parts;
        using var stream = AssetLoader.Open(new Uri($"avares://Palitra.App/Assets/icons/{name}.svg"));
        return Loaded[name] = [.. XDocument.Load(stream).Descendants().Where(e => e.Name.LocalName == "path").Select(e =>
        {
            string Text(string key, string otherwise) => (string?)e.Attribute(key) ?? otherwise;
            return new Part(Geometry.Parse(Text("d", "")), Text("fill", "none"), Text("stroke", "none"),
                double.Parse(Text("stroke-width", "1"), CultureInfo.InvariantCulture),
                [.. Text("stroke-dasharray", "").Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Select(d => double.Parse(d, CultureInfo.InvariantCulture))]);
        })];
    }

    public static Control Create(string name, double size = 16)
    {
        // The Shapes button of the Tools window is twice as wide as the others.
        var wide = name == "shapes-wide";
        var canvas = new Canvas { Width = wide ? 32 : 16, Height = 16 };
        foreach (var part in Load(name))
        {
            var path = new Path { Data = part.Data, StrokeThickness = part.Width, StrokeJoin = PenLineJoin.Round };
            if (part.Dash.Length > 0) path.StrokeDashArray = [.. part.Dash];
            Color(path, Shape.FillProperty, part.Fill);
            Color(path, Shape.StrokeProperty, part.Stroke);
            canvas.Children.Add(path);
        }
        return new Viewbox { Width = wide ? size * 2 : size, Height = size, Child = canvas };
    }

    private static void Color(Path path, AvaloniaProperty property, string color)
    {
        if (color == "currentColor") path.Paint(property, "Ink");
        else if (color != "none") path.SetValue(property, Brush.Parse(color));
    }

    /// <summary>A shape from SVG path data in a 24 by 24 square, filled blue.</summary>
    public static Control Draw(string data, double size = 16) => new Viewbox
    {
        Width = size, Height = size,
        Child = new Path
        {
            Data = Geometry.Parse(data), Width = 24, Height = 24, StrokeThickness = 1.4,
            StrokeJoin = PenLineJoin.Round, Fill = Brush.Parse("#4C93CF"), Stroke = Brush.Parse("#2A5F94"),
        },
    };

    public static Button Button(string icon, string tip, Action click, double size = 16)
    {
        var button = new Button { Content = Create(icon, size), Focusable = false, Classes = { "flat" } };
        ToolTip.SetTip(button, tip);
        button.Click += (_, _) => click();
        return button;
    }
}
