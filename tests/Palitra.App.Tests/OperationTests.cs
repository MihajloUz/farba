using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.LogicalTree;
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task A_slow_effect_can_be_cancelled_after_ok(bool cancel) => Ui.Run(async () =>
    {
        var rig = new Rig();
        rig.Window.ShowSample(new Document(2400, 1800));
        var surface = rig.Window.ActiveDocument.Layers[0].Surface;
        for (var y = 0; y < surface.Height; y++) surface.Row(y).Fill(y % 50 < 25 ? Grey : new Bgra(0, 0, 0, 255));
        rig.Window.Run("effect.median");
        Slide(rig.Window.OpenOperation!, 0, 40);
        Push(rig.Window.OpenOperation!, "OK");
        await Until(() => rig.Window.SlowOperation is not null);
        if (cancel) rig.Window.SlowOperation!.Close(false);
        for (var i = 0; i < 6 && rig.Window.SlowOperation is not null; i++)
            try { await Until(() => rig.Window.SlowOperation is null); } catch (Xunit.Sdk.XunitException) when (i < 5) { }
        await Until(() => rig.Window.ActiveDocument.History.Entries.Count == (cancel ? 0 : 1));
        if (cancel) Assert.Equal(Grey, surface[5, 24]);
        Assert.Empty(rig.Dialogs.Errors);
        rig.Drop();
    });

    [Fact]
    public Task A_typed_white_point_leaves_the_black_point_alone() => Ui.Run(() =>
    {
        var editor = new LevelsEditor(new Histogram());
        var same = new LevelsChannel(50, 255, 1, 0, 255);
        editor.Value = new LevelsSettings(new(0, 255, 1, 0, 255), same, same, same);
        var white = editor.GetLogicalDescendants().OfType<NumericUpDown>().First();
        foreach (var typed in new[] { 2, 20, 200 }) white.Value = typed;
        Assert.Equal(new LevelsChannel(50, 200, 1, 0, 255), ((LevelsSettings)editor.Value).Red);
    });

    [Fact]
    public Task The_selection_border_moves_only_while_there_is_a_selection() => Ui.Run(() =>
    {
        var rig = new Rig();
        var view = rig.Window.GetVisualDescendants().OfType<SelectionView>().Single();
        rig.Window.Activate();
        Assert.False(view.Moving);
        rig.Window.Run("edit.selectAll");
        Assert.True(view.Moving);
        Assert.False(view.Tinted);
        rig.Window.SelectTool("magic-wand");
        Assert.True(view.Tinted);
        rig.Window.Run("edit.deselect");
        Assert.False(view.Moving);
        rig.Drop();
    });

    [Fact]
    public void Loops_go_around_each_part_of_a_selection_and_its_hole()
    {
        // A ring, and a square that touches it only at a corner.
        var mask = new SelectionMask(12, 12);
        for (var y = 1; y < 7; y++)
            for (var x = 1; x < 7; x++)
                if (x is 1 or 6 || y is 1 or 6) mask[x, y] = 255;
        for (var y = 7; y < 9; y++)
            for (var x = 7; x < 9; x++) mask[x, y] = 255;
        var document = new Document(12, 12);
        document.Select(mask, CombineMode.Replace);

        var edges = Outline.Of(document.Selection);
        var loops = Outline.Loops(edges);

        Assert.Equal(edges.Count, loops.Sum(l => l.Count));
        static int Length((int X, int Y) a, (int X, int Y) b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);
        Assert.Equal(edges.Sum(e => Length((e.X1, e.Y1), (e.X2, e.Y2))),
            loops.Sum(l => l.Select((p, i) => Length(p, l[(i + 1) % l.Count])).Sum()));
    }
}
