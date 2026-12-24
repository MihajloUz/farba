// Draws the Palitra window to PNG files without showing anything on the screen.
// Usage: shot <output folder> [picture] [names of the pictures to draw, all without any]
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Palitra.App;

var folder = args[0];
Directory.CreateDirectory(folder);
AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .SetupWithoutStarting();

void Shot(string name, ThemeVariant theme, string tool, int width = 1202, int height = 867, Action<MainWindow>? then = null)
{
    if (args.Length > 2 && !args[2..].Contains(name)) return;
    Application.Current!.RequestedThemeVariant = theme;
    MainWindow window = null!;
    window = new MainWindow(new Engine(), new Dialogs(() => window), new SystemClipboard(() => window.Clipboard))
        { Width = width, Height = height };
    if (args.Length > 1) window.OpenWhenShown(args[1]);
    window.Show();
    for (var i = 0; i < 20; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(20); }
    window.SelectTool(tool);
    then?.Invoke(window);
    for (var i = 0; i < 5; i++) { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); }
    if (window.OpenOperation is { } dialog)
    {
        for (var i = 0; i < 20; i++) { Dispatcher.UIThread.RunJobs(); Thread.Sleep(20); }
        using var inside = dialog.CaptureRenderedFrame();
        inside?.Save(Path.Combine(folder, name + "-dialog.png"), new PngBitmapEncoderOptions());
    }
    using var frame = window.CaptureRenderedFrame();
    frame?.Save(Path.Combine(folder, name + ".png"), new PngBitmapEncoderOptions());
}

Shot("light", ThemeVariant.Light, "move-pixels");
Shot("dark", ThemeVariant.Dark, "brush");
Shot("text", ThemeVariant.Light, "text");
Shot("shapes", ThemeVariant.Light, "shapes");
Shot("wand", ThemeVariant.Light, "magic-wand", 1202, 700);
Shot("small", ThemeVariant.Light, "brush", 800, 600);
Shot("recolor", ThemeVariant.Dark, "recolor");
Shot("line", ThemeVariant.Light, "line");
Shot("select", ThemeVariant.Light, "select-rectangle", then: w => w.Run("edit.selectAll"));
Shot("menu", ThemeVariant.Light, "brush", then: w => Menu(w, 1));
Shot("menu-dark", ThemeVariant.Dark, "brush", then: w => Menu(w, 4));
Shot("list", ThemeVariant.Light, "eraser", then: w => w.Run("tools.list"));
Shot("more", ThemeVariant.Light, "fill", then: w => w.GetVisualDescendants().OfType<ColorsView>().Single().Expanded = true);
Shot("lasso", ThemeVariant.Dark, "select-ellipse", then: w =>
{
    var mask = new Palitra.Core.SelectionMask(w.ActiveDocument.Width, w.ActiveDocument.Height);
    for (var y = 0; y < mask.Height; y++)
        for (var x = 0; x < mask.Width; x++)
            if (Math.Pow((x - 380) / 220.0, 2) + Math.Pow((y - 220) / 160.0, 2) < 1) mask[x, y] = 255;
    w.ActiveDocument.Select(mask, Palitra.Core.CombineMode.Replace);
});
Shot("tile", ThemeVariant.Dark, "brush", 945, 1022);
Shot("rulers", ThemeVariant.Dark, "gradient", then: w => { w.Run("view.rulers"); w.Run("view.pixelGrid"); });
Shot("view", ThemeVariant.Light, "brush", then: w => { w.Run("view.rulers"); Menu(w, 2); });
Shot("adjustments", ThemeVariant.Dark, "brush", then: w => Menu(w, 5));
Shot("effects", ThemeVariant.Light, "brush", then: w => Menu(w, 6));
Shot("curves", ThemeVariant.Dark, "brush", then: w => w.Run("adjust.curves"));
Shot("levels", ThemeVariant.Light, "brush", then: w => w.Run("adjust.levels"));
Shot("hue", ThemeVariant.Dark, "brush", then: w => w.Run("adjust.hue-saturation"));
Shot("pixelate", ThemeVariant.Light, "brush", then: w => w.Run("effect.pixelate"));
Shot("noise", ThemeVariant.Dark, "brush", then: w => w.Run("effect.add-noise"));
Console.WriteLine("done");

static void Menu(MainWindow window, int index)
{
    var item = (MenuItem)window.GetVisualDescendants().OfType<Menu>().Single().Items[index]!;
    item.IsSubMenuOpen = true;
}
