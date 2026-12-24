using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Palitra.Core;
using Xunit;

namespace Palitra.App.Tests;

public class TabCloseTests
{
    private static Rig TwoTabs()
    {
        var rig = new Rig();
        rig.Clipboard.Content = new Surface(8, 8);
        rig.Window.Run("edit.pasteImage");
        Dispatcher.UIThread.RunJobs();
        rig.Window.Tabs[1].Unsaved = false;
        return rig;
    }

    private static void Click(Rig rig, Func<Control> find, MouseButton button = MouseButton.Left)
    {
        // The tab strip is rebuilt on refresh, so the control is looked up after the UI settles.
        Dispatcher.UIThread.RunJobs();
        var target = find();
        var at = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), rig.Window)!.Value;
        rig.Window.MouseDown(at, button);
        rig.Window.MouseUp(at, button);
        Dispatcher.UIThread.RunJobs();
    }

    private static Button CloseButton(Rig rig, int tab) =>
        rig.Window.TabCards[tab].GetLogicalDescendants().OfType<Button>().Single();

    private static void AssertCanvasShowsAnOpenTab(Rig rig) => Assert.Contains(rig.Window.Canvas.Tab, rig.Window.Tabs);

    [Theory]
    [InlineData(0)] // the inactive tab
    [InlineData(1)] // the active one
    public Task The_x_closes_that_tab_and_shows_an_open_one(int index) => Ui.Run(() =>
    {
        var rig = TwoTabs();
        var closed = rig.Window.Tabs[index];

        Click(rig, () => CloseButton(rig, index));

        Assert.DoesNotContain(closed, rig.Window.Tabs);
        Assert.Single(rig.Window.Tabs);
        AssertCanvasShowsAnOpenTab(rig);
        Assert.Same(rig.Window.Tabs[0].Document, rig.Window.ActiveDocument);
    });

    [Fact]
    public Task Closing_the_only_tab_leaves_a_fresh_image() => Ui.Run(() =>
    {
        var rig = new Rig();
        var closed = rig.Window.Tabs[0];
        Click(rig, () => CloseButton(rig, 0));
        Assert.DoesNotContain(closed, rig.Window.Tabs);
        AssertCanvasShowsAnOpenTab(rig);
    });

    [Theory]
    [InlineData(CloseChoice.Save)]
    [InlineData(CloseChoice.Discard)]
    public Task The_x_after_the_prompt_shows_an_open_tab(CloseChoice choice) => Ui.Run(() =>
    {
        var rig = TwoTabs();
        rig.Window.Tabs[0].Unsaved = true;
        rig.Dialogs.Choice = choice;
        rig.Dialogs.SavePath = "/tmp/a.png";
        var closed = rig.Window.Tabs[0];

        Click(rig, () => CloseButton(rig, 0));

        Assert.DoesNotContain(closed, rig.Window.Tabs);
        AssertCanvasShowsAnOpenTab(rig);
    });

    [Fact]
    public Task A_middle_click_closes_without_selecting_first() => Ui.Run(() =>
    {
        var rig = TwoTabs();
        var stays = rig.Window.Tabs[1];
        Click(rig, () => rig.Window.TabCards[0], MouseButton.Middle);
        Assert.Equal([stays], rig.Window.Tabs);
        AssertCanvasShowsAnOpenTab(rig);
    });

    [Fact]
    public Task Closing_a_saved_picture_with_a_live_fill_asks() => Ui.Run(() =>
    {
        var dialogs = new FakeDialogs();
        var window = new MainWindow(new Engine(), dialogs, new FakeClipboard()) { Width = 1200, Height = 800 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.SelectTool("fill");
        var at = window.Canvas.TranslatePoint(window.Canvas.Tab!.View.ToView(new Point(400, 300)), window)!.Value;
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.Canvas.Tool!.HasLiveEdit);

        var x = window.TabCards[0].GetLogicalDescendants().OfType<Button>().Single();
        x.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, dialogs.Prompts);
        Assert.Single(window.Tabs);
        Assert.Contains(window.Canvas.Tab, window.Tabs);
    });
}
