using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Xunit;

namespace Palitra.App.Tests;

public class TabStripTests
{
    private static Rig Three()
    {
        var rig = new Rig();
        rig.Dialogs.Size = (10, 10);
        rig.Window.Run("file.new");
        rig.Window.Run("file.new");
        Dispatcher.UIThread.RunJobs();
        return rig;
    }

    private static Point Middle(Rig rig, int index)
    {
        var card = rig.Window.TabCards[index];
        return card.TranslatePoint(new Point(20, card.Bounds.Height / 2), rig.Window)!.Value;
    }

    private static MenuItem Entry(Rig rig, int index, string title) =>
        rig.Window.TabCards[index].ContextMenu!.Items.OfType<MenuItem>().Single(i => (string)i.Header! == title);

    [Fact]
    public Task Dragging_a_tab_moves_it() => Ui.Run(() =>
    {
        var rig = Three();
        var names = rig.Window.Tabs.Select(t => t.Name).ToList();
        var (from, to) = (Middle(rig, 0), Middle(rig, 2) + new Point(130, 0));
        rig.Window.MouseDown(from, MouseButton.Left);
        rig.Window.MouseMove(to, RawInputModifiers.LeftMouseButton);
        rig.Window.MouseUp(to, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal([names[1], names[2], names[0]], rig.Window.Tabs.Select(t => t.Name));
    });

    [Fact]
    public Task Open_folder_shows_where_the_file_is() => Ui.Run(() =>
    {
        var rig = new Rig();
        Assert.False(Entry(rig, 0, "Open folder").IsEnabled);
        rig.Dialogs.SavePath = "/home/x/pictures/a.png";
        rig.Press(Key.S, KeyModifiers.Control);

        Entry(rig, 0, "Open folder").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(["/home/x/pictures"], rig.Dialogs.Folders);
    });

    [Fact]
    public Task Alt_minus_opens_the_menu_of_the_current_tab() => Ui.Run(() =>
    {
        var rig = Three();
        rig.Press(Key.OemMinus, KeyModifiers.Alt);
        Assert.True(rig.Window.TabCards[2].ContextMenu!.IsOpen);
    });
}

public class DoublePressTests
{
    private static Rig Zoomed()
    {
        var rig = new Rig();
        rig.Window.Canvas.ZoomTo(8);
        rig.Window.Canvas.ShowImagePoint(new Point(400, 300), new Point(100, 100));
        return rig;
    }

    private static Point TopLeft(Rig rig) => rig.Window.Canvas.Tab!.View.ToImage(default);

    [Theory]
    [InlineData(Key.Home)]
    [InlineData(Key.End)]
    public Task Twice_jumps_to_the_corner(Key key) => Ui.Run(() =>
    {
        var rig = Zoomed();
        var view = rig.Window.Canvas.Tab!.View;
        rig.Press(key);
        rig.Press(key);
        var corner = key == Key.Home
            ? view.ToView(default)
            : view.ToView(new Point(800, 600)) - new Point(rig.Window.Canvas.Bounds.Width, rig.Window.Canvas.Bounds.Height);
        Assert.InRange(corner.X, -1, 1);
        Assert.InRange(corner.Y, -1, 1);
    });

    [Fact]
    public Task Two_slow_presses_only_scroll_twice() => Ui.Run(() =>
    {
        var rig = Zoomed();
        var before = TopLeft(rig);
        rig.Press(Key.Home);
        Thread.Sleep(700);
        rig.Press(Key.Home);
        Assert.Equal(before.Y, TopLeft(rig).Y, 3);
        Assert.True(TopLeft(rig).X < before.X);
    });
}

public class ShortcutListTests
{
    [Fact]
    public Task Help_lists_every_shortcut() => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Window.Run("help.shortcuts");
        Dispatcher.UIThread.RunJobs();
        var list = rig.Dialogs.Listed!;
        Assert.Contains(("Undo", "Ctrl+Z"), list);
        Assert.Contains(("Paintbrush", "B"), list);
        Assert.Contains(list, row => row.What == "Save" && row.Keys == "Ctrl+S");
        Assert.DoesNotContain(list, row => row.What.Contains('_') || row.Keys.Contains("Oem") || row.Keys.Length == 0);
        Assert.Contains(("Paste selection outline", "Ctrl+Shift+Alt+V"), list);
        Assert.Contains(("Fill selection", "Backspace"), list);
        Assert.Contains(("Image 1", "Ctrl+1, Alt+1"), list);
        Assert.Contains(("Deselect", "Ctrl+D, Enter"), list);
        Assert.Contains(("Actual size", "Ctrl+0, Ctrl+Numpad 0"), list);
        Assert.Contains(("Zoom in", "Ctrl+Plus, Ctrl+Numpad Plus"), list);
    });
}
