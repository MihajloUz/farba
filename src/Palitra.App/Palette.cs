using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace Palitra.App;

/// <summary>The interface colors: white and light grey with blue marks, or the same in near black.</summary>
public static class Palette
{
    private static readonly (string Key, string Light, string Dark)[] Colors =
    [
        ("Workspace", "#CFCFCF", "#303030"),
        ("Chrome", "#FFFFFF", "#202020"),
        ("TitleBar", "#FFFFFF", "#000000"),
        ("FrameLine", "#B9B9B9", "#66666A"),
        ("Divider", "#A9BFD6", "#5A6470"),
        ("Status", "#F1F1F1", "#202020"),
        ("Panel", "#F0F0F0", "#282828"),
        ("PanelHead", "#FFFFFF", "#202020"),
        ("Line", "#B8B8B8", "#4A4A4A"),
        ("Ink", "#000000", "#FFFFFF"),
        ("Muted", "#707070", "#A0A0A0"),
        ("Accent", "#0078D7", "#0078D7"),
        ("Selected", "#BFDDF5", "#1B486C"),
        ("SelectedLine", "#0078D7", "#2E86C9"),
        ("Hover", "#E5F1FB", "#383F46"),
        ("HoverLine", "#7AB8EA", "#4F6F8A"),
        ("Field", "#FFFFFF", "#1A1A1A"),
        ("FieldLine", "#7A7A7A", "#6A6A6A"),
        ("Tick", "#333333", "#D8D8D8"),
        ("Push", "#E1E1E1", "#3A3A3A"),
        ("PushLine", "#ADADAD", "#5A5A5A"),
        // Names the Fluent theme looks up for its menus.
        ("MenuFlyoutPresenterBackground", "#FFFFFF", "#2A2A2A"),
        ("MenuFlyoutPresenterBorderBrush", "#A0A0A0", "#555555"),
        ("MenuFlyoutItemBackgroundPointerOver", "#CDE6F8", "#1B486C"),
        ("MenuFlyoutItemBackgroundPressed", "#BFDDF5", "#1B486C"),
        ("MenuFlyoutSubItemBackgroundSubMenuOpened", "#CDE6F8", "#1B486C"),
    ];

    public static void Apply(Application app)
    {
        var fluent = new FluentTheme { DensityStyle = DensityStyle.Compact };
        fluent.Palettes[ThemeVariant.Light] = new ColorPaletteResources
            { Accent = Color.Parse("#0078D7"), RegionColor = Color.Parse("#FFFFFF") };
        fluent.Palettes[ThemeVariant.Dark] = new ColorPaletteResources
            { Accent = Color.Parse("#0078D7"), RegionColor = Color.Parse("#202020") };
        app.Styles.Add(fluent);
        app.Styles.Add(new Look());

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
        resources["ControlCornerRadius"] = resources["OverlayCornerRadius"] = default(CornerRadius);
        resources["MenuFlyoutItemThemePadding"] = resources["MenuFlyoutItemThemePaddingNarrow"] = new Thickness(8, 2);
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
