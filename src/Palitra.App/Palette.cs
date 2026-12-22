using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace Palitra.App;

/// <summary>Palitra's colors: warm paper with a madder accent, or slate with an apricot one.</summary>
public static class Palette
{
    private static readonly (string Key, string Light, string Dark)[] Colors =
    [
        ("Workspace", "#D9D3C7", "#141519"),
        ("Chrome", "#F4F0E8", "#1F2127"),
        ("Panel", "#FCFAF6", "#272A32"),
        ("PanelHead", "#EBE5D9", "#30343D"),
        ("Line", "#CFC7B6", "#3D414C"),
        ("Ink", "#2A2620", "#E8E6E1"),
        ("Muted", "#6F675A", "#9DA0A8"),
        ("Accent", "#A8324A", "#F2A65A"),
        ("Selected", "#F1D9DC", "#4A3B30"),
    ];

    public static void Apply(Application app)
    {
        var fluent = new FluentTheme();
        fluent.Palettes[ThemeVariant.Light] = new ColorPaletteResources { Accent = Color.Parse("#A8324A") };
        fluent.Palettes[ThemeVariant.Dark] = new ColorPaletteResources { Accent = Color.Parse("#C77B36") };
        app.Styles.Add(fluent);

        var light = new ResourceDictionary();
        var dark = new ResourceDictionary();
        foreach (var (key, l, d) in Colors)
        {
            light[key] = new SolidColorBrush(Color.Parse(l));
            dark[key] = new SolidColorBrush(Color.Parse(d));
        }
        var resources = new ResourceDictionary();
        resources.ThemeDictionaries[ThemeVariant.Light] = light;
        resources.ThemeDictionaries[ThemeVariant.Dark] = dark;
        app.Resources.MergedDictionaries.Add(resources);
    }

    public static IBrush Brush(Control control, string key) =>
        control.TryFindResource(key, control.ActualThemeVariant, out var value) && value is IBrush brush
            ? brush
            : Brushes.Gray;

    public static T Paint<T>(this T control, AvaloniaProperty property, string key) where T : Control
    {
        control.Bind(property, control.GetResourceObservable(key));
        return control;
    }
}
