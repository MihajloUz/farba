using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Palitra.Core;
using Xunit;

namespace Palitra.App.Tests;

public class OptionTests
{
    private static MainWindow Window()
    {
        var window = new MainWindow(new Engine(), new FakeDialogs(), new FakeClipboard()) { Width = 1200, Height = 800 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    [Fact]
    public Task No_tool_or_option_is_greyed_out() => Ui.Run(() =>
    {
        var window = Window();
        foreach (var tool in ToolCatalog.All)
        {
            Assert.True(window.IsToolAvailable(tool.Id), tool.Id);
            window.SelectTool(tool.Id);
            Dispatcher.UIThread.RunJobs();
            var fields = window.OptionControls.SelectMany(c => c.GetSelfAndVisualDescendants().OfType<Control>())
                .Where(c => c is CheckBox or ComboBox or NumericUpDown && c.IsVisible);
            Assert.All(fields, f => Assert.True(f.IsEnabled, $"{tool.Id}: {f.GetType().Name}"));
        }
    });

    [Theory]
    [InlineData(AfterPick.Stay, "color-picker")]
    [InlineData(AfterPick.PreviousTool, "fill")]
    [InlineData(AfterPick.Pencil, "pencil")]
    public Task After_a_pick_the_chosen_tool_is_active(AfterPick after, string expected) => Ui.Run(() =>
    {
        var window = Window();
        window.SelectTool("fill");
        window.SelectTool("color-picker");
        window.Context.AfterPick = after;
        var middle = window.Canvas.TranslatePoint(new(window.Canvas.Bounds.Width / 2, window.Canvas.Bounds.Height / 2), window)!.Value;
        window.MouseDown(middle, MouseButton.Left);
        window.MouseUp(middle, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(expected, window.ToolId);
    });
}
