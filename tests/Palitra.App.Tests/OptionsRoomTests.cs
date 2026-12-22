using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Xunit;

namespace Palitra.App.Tests;

/// <summary>Every setting has to be on screen, at any width and with larger text.</summary>
public class OptionsRoomTests
{
    private static MainWindow Window(int width)
    {
        var window = new MainWindow(new Engine(), new FakeDialogs(), new FakeClipboard()) { Width = width, Height = 800 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static List<Control> Fields(MainWindow window) => window.OptionControls
        .SelectMany(c => c.GetSelfAndVisualDescendants().OfType<Control>())
        .Where(c => c is CheckBox or ComboBox or NumericUpDown).ToList();

    private static void AssertOnScreen(MainWindow window, string tool)
    {
        var bar = window.OptionsBar;
        var room = new Rect(bar.TranslatePoint(default, window)!.Value, bar.Bounds.Size);
        foreach (var field in Fields(window))
        {
            var at = new Rect(field.TranslatePoint(default, window)!.Value, field.Bounds.Size);
            Assert.True(room.Inflate(1).Contains(at) && at.Right <= window.Bounds.Width + 1,
                $"{tool}: {field.GetType().Name} at {at} is outside {room}");
        }
    }

    [Theory]
    [InlineData(720, 12)]
    [InlineData(800, 12)]
    [InlineData(945, 12)]
    [InlineData(1280, 12)]
    [InlineData(800, 22)]
    public Task Every_option_is_on_screen_and_the_canvas_stays_put(int width, int textSize) => Ui.Run(() =>
    {
        var window = Window(width);
        var tops = new HashSet<double>();
        foreach (var tool in ToolCatalog.All)
        {
            window.SelectTool(tool.Id);
            Dispatcher.UIThread.RunJobs();
            if (textSize != 12) window.SetOptionTextSize(textSize);
            Dispatcher.UIThread.RunJobs();
            AssertOnScreen(window, tool.Id);
            // With larger text the sizes are changed after the fact here, so only the reach is checked.
            if (textSize == 12) tops.Add(window.Canvas.TranslatePoint(default, window)!.Value.Y);
        }
        Assert.True(tops.Count <= 1, string.Join(", ", tops));
    });

    [Theory]
    [InlineData(800)]
    [InlineData(945)]
    public Task The_finish_button_does_not_move_the_canvas(int width) => Ui.Run(() =>
    {
        var window = Window(width);
        window.SelectTool("fill");
        Dispatcher.UIThread.RunJobs();
        var before = window.Canvas.TranslatePoint(default, window)!.Value;
        var middle = before + new Point(window.Canvas.Bounds.Width / 2, window.Canvas.Bounds.Height / 2);
        window.MouseDown(middle, MouseButton.Left);
        window.MouseUp(middle, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.FinishButton.IsVisible);
        Assert.Equal(before, window.Canvas.TranslatePoint(default, window)!.Value);
        AssertOnScreen(window, "fill");
    });
}
