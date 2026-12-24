using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Palitra.Core;
using Palitra.IO;

namespace Palitra.App;

public enum CloseChoice { Save, Discard, Cancel }
public enum FlatChoice { Flatten, KeepLayers, Cancel }
public enum CanvasFill { Transparent, Primary, Secondary, White, Black }

/// <summary>What to do with a picture larger than the canvas it is added to.</summary>
public enum GrowChoice { Enlarge, Keep, Cancel }

public interface IDialogs
{
    /// <summary>Opens the folder in the file manager.</summary>
    Task OpenFolder(string path);
    Task ShowShortcuts(IReadOnlyList<(string What, string Keys)> rows);
    /// <param name="width">The canvas size that would hold the whole picture.</param>
    Task<GrowChoice> AskGrow(int width, int height);
    /// <param name="note">Set when the file on disk is missing something, to say what.</param>
    Task<CloseChoice> AskUnsaved(string name, string? note);
    /// <summary>Returns the chosen extension, or null to leave the file as it is.</summary>
    Task<string?> OfferKeeping(string message, IReadOnlyList<string> formats);
    Task<string?> PickOpen();
    Task<string?> PickSave(string suggestedName);
    Task<FlatChoice> AskFlatten(string fileName);
    Task<SaveOptions?> AskSaveOptions(string extension, SaveOptions current);
    Task<(int Width, int Height)?> AskSize(string title, int width, int height);
    Task<(int Width, int Height, Resampling Mode)?> AskResize(int width, int height);
    Task<(int Width, int Height, Anchor Anchor, CanvasFill Fill)?> AskCanvas(int width, int height);
    Task<LayerProperties?> AskLayer(LayerProperties current);
    Task ShowError(string message);
    Task<bool> AskPrint(string name);
}

public sealed class Dialogs(Func<Window> owner) : IDialogs
{
    private static readonly FilePickerFileType[] SaveTypes =
    [
        new("PNG") { Patterns = ["*.png"] },
        new("JPEG") { Patterns = ["*.jpg", "*.jpeg"] },
        new("BMP") { Patterns = ["*.bmp"] },
        new("WebP") { Patterns = ["*.webp"] },
        new($"{AppInfo.Name} layered image") { Patterns = ["*.palitra"] },
    ];

    public async Task<string?> PickOpen()
    {
        var all = new FilePickerFileType("Images") { Patterns = SaveTypes.SelectMany(t => t.Patterns!).ToList() };
        var files = await owner().StorageProvider.OpenFilePickerAsync(
            new FilePickerOpenOptions { Title = "Open", FileTypeFilter = [all, FilePickerFileTypes.All] });
        return files.Count == 0 ? null : files[0].TryGetLocalPath();
    }

    public async Task<string?> PickSave(string suggestedName)
    {
        var file = await owner().StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save as",
            SuggestedFileName = suggestedName,
            DefaultExtension = System.IO.Path.GetExtension(suggestedName).TrimStart('.'),
            FileTypeChoices = SaveTypes,
        });
        return file?.TryGetLocalPath();
    }

    private static TextBlock Text(string text) =>
        new() { Text = text, TextWrapping = TextWrapping.Wrap, MaxWidth = 380 };

    /// <summary>Closing the window or pressing Esc returns the default value.</summary>
    private async Task<T?> Ask<T>(string title, Control body, params (string Label, Func<T?> Result)[] buttons)
    {
        var dialog = new Window
        {
            Title = title,
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right,
        };
        foreach (var (label, result) in buttons)
        {
            var button = new Button
            {
                Content = label, MinWidth = 76,
                IsDefault = row.Children.Count == 0,
                IsCancel = label is "Cancel" or "Close",
            };
            button.Click += (_, _) => dialog.Close(result());
            row.Children.Add(button);
        }
        DialogFrame.Fill(dialog, new StackPanel { Margin = new Thickness(14, 12), Spacing = 14, Children = { body, row } });
        return await dialog.ShowDialog<T?>(owner());
    }

    public async Task<CloseChoice> AskUnsaved(string name, string? note) =>
        await Ask<CloseChoice?>("Unsaved changes",
            Text(note is null ? $"Save the changes to {name}?" : $"{note} Save another copy that keeps everything?"),
            (note is null ? "Save" : "Save copy…", () => CloseChoice.Save),
            ("Don't save", () => CloseChoice.Discard),
            ("Cancel", () => CloseChoice.Cancel)) ?? CloseChoice.Cancel;

    public Task OpenFolder(string path) =>
        owner().Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(path));

    public Task ShowShortcuts(IReadOnlyList<(string What, string Keys)> rows)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        foreach (var (what, keys) in rows)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var row = grid.RowDefinitions.Count - 1;
            var name = new TextBlock { Text = what, Margin = new Thickness(0, 2, 24, 2) };
            var key = new TextBlock { Text = keys, Margin = new Thickness(0, 2, 16, 2) };
            Grid.SetRow(name, row);
            Grid.SetRow(key, row);
            Grid.SetColumn(key, 1);
            grid.Children.Add(name);
            grid.Children.Add(key);
        }
        return Ask<bool>("Keyboard shortcuts", new ScrollViewer { Content = grid, MaxHeight = 420 }, ("Close", () => true));
    }

    public async Task<GrowChoice> AskGrow(int width, int height) =>
        await Ask<GrowChoice?>("Larger than the canvas",
            Text($"The picture does not fit. Enlarge the canvas to {width} × {height}?"),
            ("Enlarge canvas", () => GrowChoice.Enlarge),
            ("Keep size", () => GrowChoice.Keep),
            ("Cancel", () => GrowChoice.Cancel)) ?? GrowChoice.Cancel;

    public Task<string?> OfferKeeping(string message, IReadOnlyList<string> formats) =>
        Ask<string>("The file does not hold everything", Text(message),
            [.. formats.Select(f => ($"Save a {f} copy…", (Func<string?>)(() => f))), ("Close", () => null)]);

    public Task ShowError(string message) => Ask<bool>("Something went wrong", Text(message), ("Close", () => true));

    public Task<bool> AskPrint(string name) =>
        Ask<bool>("Print", Text($"Print {name} on the default printer? A picture larger than the page is made to fit."),
            ("Print", () => true), ("Cancel", () => false));

    public async Task<FlatChoice> AskFlatten(string fileName) =>
        await Ask<FlatChoice?>("Layers will be merged",
            Text($"{fileName} can hold only one layer. Save a merged copy there, or keep the layers in a .palitra file?"),
            ("Keep layers", () => FlatChoice.KeepLayers),
            ("Save merged", () => FlatChoice.Flatten),
            ("Cancel", () => FlatChoice.Cancel)) ?? FlatChoice.Cancel;

    public async Task<SaveOptions?> AskSaveOptions(string extension, SaveOptions current)
    {
        var quality = Number(current.Quality, 100);
        var lossless = new CheckBox { IsChecked = current.Lossless };
        (string, Control)[] rows = extension == ".webp"
            ? [("Quality", quality), ("Lossless", lossless)]
            : [("Quality", quality)];
        return await Ask<SaveOptions>("Save options", Form(rows),
            ("Save", () => new SaveOptions
            {
                Quality = (int)(quality.Value ?? current.Quality),
                Lossless = lossless.IsChecked == true,
            }),
            ("Cancel", () => null));
    }

    private static NumericUpDown Number(int value, int max) => new()
    {
        Value = value, Minimum = 1, Maximum = max, Increment = 1, FormatString = "0", Width = 180,
    };

    private static Grid Form(params (string Label, Control Field)[] rows)
    {
        var grid = new Grid { ColumnDefinitions = new("Auto,Auto"), RowSpacing = 8, ColumnSpacing = 12 };
        foreach (var (label, field) in rows)
        {
            var index = grid.RowDefinitions.Count;
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRow(text, index);
            Grid.SetRow(field, index);
            Grid.SetColumn(field, 1);
            grid.Children.Add(text);
            grid.Children.Add(field);
        }
        return grid;
    }

    public async Task<(int Width, int Height)?> AskSize(string title, int width, int height)
    {
        var w = Number(width, Document.MaxDimension);
        var h = Number(height, Document.MaxDimension);
        return await Ask<(int, int)?>(title, Form(("Width (px)", w), ("Height (px)", h)),
            ("OK", () => ((int)(w.Value ?? width), (int)(h.Value ?? height))),
            ("Cancel", () => null));
    }

    private static ComboBox Pick<T>(T selected) where T : struct, Enum =>
        new() { ItemsSource = Enum.GetValues<T>(), SelectedItem = selected, Width = 180 };

    public async Task<(int Width, int Height, Resampling Mode)?> AskResize(int width, int height)
    {
        var size = new ResizeForm(width, height);
        var mode = Pick(Resampling.Bicubic);
        var body = new StackPanel { Spacing = 8, Children = { size, Form(("Resampling", mode)) } };
        return await Ask<(int, int, Resampling)?>("Resize", body,
            ("OK", () => (size.Result.Width, size.Result.Height, (Resampling)mode.SelectedItem!)),
            ("Cancel", () => null));
    }

    public async Task<(int Width, int Height, Anchor Anchor, CanvasFill Fill)?> AskCanvas(int width, int height)
    {
        var w = Number(width, Document.MaxDimension);
        var h = Number(height, Document.MaxDimension);
        var anchor = Pick(Anchor.TopLeft);
        var fill = Pick(CanvasFill.Secondary);
        return await Ask<(int, int, Anchor, CanvasFill)?>("Canvas size",
            Form(("Width (px)", w), ("Height (px)", h), ("Keep at", anchor), ("Fill new space", fill)),
            ("OK", () => ((int)(w.Value ?? width), (int)(h.Value ?? height),
                (Anchor)anchor.SelectedItem!, (CanvasFill)fill.SelectedItem!)),
            ("Cancel", () => null));
    }

    public async Task<LayerProperties?> AskLayer(LayerProperties current)
    {
        var name = new TextBox { Text = current.Name, Width = 220 };
        var visible = new CheckBox { IsChecked = current.Visible };
        var opacity = new Slider { Minimum = 0, Maximum = 255, Value = current.Opacity, Width = 220 };
        var mode = new ComboBox { ItemsSource = Enum.GetValues<BlendMode>(), SelectedItem = current.BlendMode, Width = 220 };
        return await Ask<LayerProperties?>("Layer properties",
            Form(("Name", name), ("Visible", visible), ("Opacity", opacity), ("Blend mode", mode)),
            ("OK", () => new LayerProperties(name.Text ?? current.Name, visible.IsChecked == true,
                (byte)Math.Round(opacity.Value), (BlendMode)mode.SelectedItem!)),
            ("Cancel", () => null));
    }
}
