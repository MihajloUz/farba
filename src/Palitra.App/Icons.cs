using Avalonia.Input;
using System.Xml.Linq;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Media;
using Avalonia.Platform;
using Path = Avalonia.Controls.Shapes.Path;

namespace Palitra.App;

/// <summary>Loads the stroke icons in Assets/icons. Each file holds plain SVG paths.</summary>
public static class Icons
{
    public static Control Create(string name, double size = 18)
    {
        using var stream = AssetLoader.Open(new Uri($"avares://Palitra.App/Assets/icons/{name}.svg"));
        var data = string.Join(' ', XDocument.Load(stream).Descendants()
            .Where(e => e.Name.LocalName == "path").Select(e => (string)e.Attribute("d")!));
        return Draw(data, size);
    }

    /// <summary>A stroke icon from SVG path data in a 24 by 24 square.</summary>
    public static Control Draw(string data, double size = 18)
    {
        var path = new Path
        {
            Data = Geometry.Parse(data),
            StrokeThickness = 1.6,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            Width = 24,
            Height = 24,
        }.Paint(Shape.StrokeProperty, "Ink");
        return new Viewbox { Width = size, Height = size, Child = path };
    }

    public static Button Button(string icon, string tip, Action click, double size = 18)
    {
        var button = new Button
        {
            Content = Create(icon, size),
            Padding = new(6),
            Background = Brushes.Transparent,
            Focusable = false,
        };
        ToolTip.SetTip(button, tip);
        // The theme fills a disabled button grey, which looks like a pressed one.
        button.Resources["ButtonBackgroundDisabled"] = Brushes.Transparent;
        button.PropertyChanged += (_, e) =>
        {
            if (e.Property == InputElement.IsEnabledProperty) button.Opacity = button.IsEnabled ? 1 : 0.35;
        };
        button.Click += (_, _) => click();
        return button;
    }
}
