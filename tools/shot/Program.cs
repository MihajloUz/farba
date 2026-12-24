// Draws the Palitra window to PNG files without showing anything on the screen.
// Usage: shot <output folder> [picture]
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
Console.WriteLine("done");

static void Menu(MainWindow window, int index)
{
    var item = (MenuItem)window.GetVisualDescendants().OfType<Menu>().Single().Items[index]!;
    item.IsSubMenuOpen = true;
}
