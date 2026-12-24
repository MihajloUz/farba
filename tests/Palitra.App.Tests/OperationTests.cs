using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Palitra.App;
using Palitra.Core;
using Palitra.Tools.Adjustments;
using Xunit;

namespace Palitra.App.Tests;

public class OperationTests
{
    private static readonly Bgra Grey = new(100, 120, 140, 255);

    private static Rig Painted()
    {
        var rig = new Rig();
        var surface = rig.Window.ActiveDocument.Layers[0].Surface;
        for (var y = 0; y < surface.Height; y++) surface.Row(y).Fill(Grey);
        surface[0, 0] = new Bgra(255, 255, 255, 255);
        return rig;
    }

    private static Bgra Pixel(Rig rig) => rig.Window.ActiveDocument.Layers[0].Surface[0, 0];

    private static async Task Until(Func<bool> done)
    {
        for (var i = 0; i < 500 && !done(); i++)
        {
            await Task.Delay(10);
            Dispatcher.UIThread.RunJobs();
        }
        Assert.True(done());
    }

    private static void Slide(OperationWindow window, int index, double value)
    {
        window.GetVisualDescendants().OfType<Slider>().ElementAt(index).Value = value;
        Dispatcher.UIThread.RunJobs();
    }

    private static void Push(OperationWindow window, string label) => window.GetVisualDescendants().OfType<Button>()
        .Single(b => b.Content is string text && text == label).RaiseEvent(new(Button.ClickEvent));

    [Fact]
    public Task Invert_colors_needs_no_window_and_is_one_undo_step() => Ui.Run(() =>
    {
        var rig = Painted();
        rig.Press(Key.I, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.Null(rig.Window.OpenOperation);
        Assert.Equal(new Bgra(0, 0, 0, 255), Pixel(rig));
        Assert.Single(rig.Window.ActiveDocument.History.Entries);
        rig.Press(Key.Z, KeyModifiers.Control);
        Assert.Equal(new Bgra(255, 255, 255, 255), Pixel(rig));
        rig.Close();
    });

    [Theory]
    [InlineData("OK", 1)]
    [InlineData("Cancel", 0)]
    public Task An_adjustment_previews_and_then_stays_or_goes(string button, int steps) => Ui.Run(async () =>
    {
        var rig = Painted();
        rig.Window.Run("adjust.brightness-contrast");
        var window = rig.Window.OpenOperation!;
        Slide(window, 0, -50);
        var dark = Pixel(rig);
        Assert.True(dark.R < 200);

        Push(window, button);
        await Until(() => rig.Window.OpenOperation is null);

        Assert.Equal(steps == 1 ? dark : new Bgra(255, 255, 255, 255), Pixel(rig));
        Assert.Equal(steps, rig.Window.ActiveDocument.History.Entries.Count);
        rig.Close();
    });

    [Theory]
    [InlineData("OK", 1)]
    [InlineData("Cancel", 0)]
    public Task An_effect_previews_and_then_stays_or_goes(string button, int steps) => Ui.Run(async () =>
    {
        var rig = Painted();
        var white = Pixel(rig);
        rig.Window.Run("effect.gaussian-blur");
        var window = rig.Window.OpenOperation!;
        Slide(window, 0, 20);
        await Until(() => Pixel(rig) != white);

        Push(window, button);
        await Until(() => rig.Window.OpenOperation is null && rig.Window.ActiveDocument.History.Entries.Count == steps);

        Assert.Equal(steps == 0, Pixel(rig) == white);
        rig.Close();
    });

    [Fact]
    public Task Repeat_runs_the_last_effect_again() => Ui.Run(async () =>
    {
        var rig = Painted();
        rig.Press(Key.F, KeyModifiers.Control);
        Assert.Empty(rig.Window.ActiveDocument.History.Entries);
        rig.Window.Run("effect.gaussian-blur");
        Push(rig.Window.OpenOperation!, "OK");
        await Until(() => rig.Window.ActiveDocument.History.Entries.Count == 1);

        await Until(() => { rig.Press(Key.F, KeyModifiers.Control); return rig.Window.ActiveDocument.History.Entries.Count == 2; });
        rig.Close();
    });

    [Fact]
    public Task The_window_starts_with_the_settings_used_last() => Ui.Run(async () =>
    {
        var rig = Painted();
        rig.Window.Run("adjust.sepia");
        Slide(rig.Window.OpenOperation!, 0, 40);
        Push(rig.Window.OpenOperation!, "OK");
        await Until(() => rig.Window.OpenOperation is null);
        rig.Window.Run("adjust.sepia");
        Assert.Equal(40, ((SliderValues)rig.Window.OpenOperation!.Value)["intensity"]);
        Push(rig.Window.OpenOperation!, "Cancel");
        await Until(() => rig.Window.OpenOperation is null);
        rig.Close();
    });

    [Fact]
    public Task Every_adjustment_and_effect_opens_and_cancels() => Ui.Run(async () =>
    {
        var rig = Painted();
        foreach (var id in rig.Window.CommandIds.Where(i => (i.StartsWith("adjust.") || i.StartsWith("effect.")) && i != "effect.repeat").ToList())
        {
            rig.Window.Run(id);
            if (rig.Window.OpenOperation is not { } window)
            {
                rig.Press(Key.Z, KeyModifiers.Control);
                continue;
            }
            Push(window, "Cancel");
            await Until(() => rig.Window.OpenOperation is null);
            Assert.Equal(new Bgra(255, 255, 255, 255), Pixel(rig));
        }
        Assert.Empty(rig.Dialogs.Errors);
        rig.Close();
    });

    [Theory]
    [InlineData(1, 50)]
    [InlineData(4, 20)]
    [InlineData(.1, 500)]
    public void Ruler_numbers_are_round_and_far_enough_apart(double zoom, double step) =>
        Assert.Equal(step, Ruler.Step(zoom), 6);

    [Fact]
    public void Red_is_on_the_right_of_the_wheel_and_yellow_below_it()
    {
        var (hue, _) = ColorWheel.Pick(.5, Math.Sqrt(3) / 2, default, KeyModifiers.None);
        Assert.Equal(60, hue, 6);
    }
}
