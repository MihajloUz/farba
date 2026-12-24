using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;

namespace Palitra.App.Tests;

public class LayoutTests
{
    private static MainWindow Window(int width = 1280, int height = 800)
    {
        var window = new MainWindow(new Engine(), new FakeDialogs(), new FakeClipboard()) { Width = width, Height = height };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    [Theory]
    [InlineData(1280, 800)]
    [InlineData(1366, 740)]
    public Task No_panel_covers_another(int width, int height) => Ui.Run(() =>
    {
        var panels = Window(width, height).PanelBounds.ToList();
        for (var i = 0; i < panels.Count; i++)
            for (var j = i + 1; j < panels.Count; j++)
                Assert.False(panels[i].Intersects(panels[j]), $"{panels[i]} and {panels[j]}");
    });

    [Fact]
    public Task The_tool_picker_is_level_with_its_options() => Ui.Run(() =>
    {
        var window = Window();
        window.SelectTool("magic-wand");
        Dispatcher.UIThread.RunJobs();
        double Middle(Control c) => c.TranslatePoint(new Point(0, c.Bounds.Height / 2), window)!.Value.Y;
        var boxes = window.GetVisualDescendants().OfType<ComboBox>().Where(c => c.IsVisible && c.Bounds.Height > 0)
            .Where(c => Middle(c) < window.Canvas.TranslatePoint(default, window)!.Value.Y).ToList();
        // Options may wrap to a second row; the first row has to line up with the picker.
        var picker = boxes.Single(b => b.Name == "ToolList");
        var first = boxes.Where(b => b != picker).Min(Middle);
        Assert.InRange(first - Middle(picker), -2, 2);
    });

    [Fact]
    public Task A_disabled_redo_is_faded_and_not_filled() => Ui.Run(() =>
    {
        var window = Window();
        window.SelectTool("fill");
        var middle = window.Canvas.TranslatePoint(new(window.Canvas.Bounds.Width / 2, window.Canvas.Bounds.Height / 2), window)!.Value;
        window.MouseDown(middle, MouseButton.Left);
        window.MouseUp(middle, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        var buttons = window.RedoControls.OfType<Button>().ToList();
        Assert.Equal(2, buttons.Count);
        Assert.All(buttons, b =>
        {
            Assert.False(b.IsEnabled);
            Assert.True(b.Opacity < 0.5);
            Assert.Equal(Colors.Transparent, ((ISolidColorBrush)b.Background!).Color);
        });
    });
}
