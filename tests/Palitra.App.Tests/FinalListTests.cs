using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Palitra.Core;
using Xunit;

namespace Palitra.App.Tests;

public class LayerDoubleClickTests
{
    private sealed class Dialogs
    {
        public static int Asked(Rig rig) => rig.Dialogs.LayersAsked.Count;
    }

    [Theory]
    [InlineData(0)] // the active top layer
    [InlineData(1)] // a layer that is not active yet
    public Task Two_clicks_on_a_row_open_its_properties(int row) => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Window.Run("layers.add");
        Dispatcher.UIThread.RunJobs();
        var control = rig.Window.LayerRows[row];
        var at = control.TranslatePoint(new Point(control.Bounds.Width - 20, control.Bounds.Height / 2), rig.Window)!.Value;
        for (var click = 0; click < 2; click++)
        {
            rig.Window.MouseDown(at, MouseButton.Left);
            rig.Window.MouseUp(at, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
        }
        var name = rig.Window.ActiveDocument.Layers[1 - row].Name;
        Assert.Equal([name], rig.Dialogs.LayersAsked);
    });
}

public class HistoryScrollTests
{
    private static Rig Long()
    {
        var rig = new Rig();
        for (var i = 0; i < 12; i++) rig.Window.Run("layers.add");
        Dispatcher.UIThread.RunJobs();
        return rig;
    }

    private static ScrollViewer List(Rig rig) => rig.Window.HistoryRows[0].FindAncestorOfType<ScrollViewer>()!;

    private static bool Shows(Rig rig, int row)
    {
        var view = List(rig);
        var control = rig.Window.HistoryRows[row];
        var top = control.TranslatePoint(default, view)!.Value.Y;
        return top >= -1 && top + control.Bounds.Height <= view.Bounds.Height + 1;
    }

    [Fact]
    public Task A_new_step_is_scrolled_into_view() => Ui.Run(() =>
    {
        var rig = Long();
        Assert.True(Shows(rig, 12));
    });

    [Fact]
    public Task Undo_and_redo_keep_the_current_step_in_view() => Ui.Run(() =>
    {
        var rig = Long();
        for (var i = 0; i < 11; i++) rig.Window.Run("edit.undo");
        Dispatcher.UIThread.RunJobs();
        Assert.True(Shows(rig, 1));
        for (var i = 0; i < 11; i++) rig.Window.Run("edit.redo");
        Dispatcher.UIThread.RunJobs();
        Assert.True(Shows(rig, 12));
    });

    [Fact]
    public Task A_list_scrolled_by_hand_stays_until_the_history_changes() => Ui.Run(() =>
    {
        var rig = Long();
        List(rig).Offset = default;
        Dispatcher.UIThread.RunJobs();
        rig.Window.SelectTool("pencil");
        rig.Window.Run("view.zoomIn");
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(0, List(rig).Offset.Y);
    });
}

public class ResizeFormTests
{
    private static (Window Window, ResizeForm Form) Open(int width, int height)
    {
        var form = new ResizeForm(width, height);
        var window = new Window { Content = form, Width = 500, Height = 400 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, form);
    }

    /// <summary>Replaces the field's text one key at a time, as a person does.</summary>
    private static void Type(Window window, NumericUpDown field, string text)
    {
        var box = field.GetVisualDescendants().OfType<TextBox>().Single();
        box.Focus();
        box.SelectAll();
        window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.None, null);
        foreach (var c in text)
        {
            window.KeyTextInput(c.ToString());
            Dispatcher.UIThread.RunJobs();
        }
    }

    private static (int, int) Shown(ResizeForm form) => ((int)form.WidthField.Value!, (int)form.HeightField.Value!);

    [Fact]
    public Task Typing_a_width_digit_by_digit_keeps_the_proportions() => Ui.Run(() =>
    {
        var (window, form) = Open(1001, 667);
        Assert.True(form.Keep.IsChecked);
        Type(window, form.WidthField, "500");
        Assert.Equal((500, 333), Shown(form));
        Assert.Equal((500, 333), form.Result);
        Type(window, form.HeightField, "667");
        Assert.Equal((1001, 667), form.Result); // from the original, so no error adds up
    });

    [Fact]
    public Task A_very_narrow_picture_never_goes_below_one_pixel() => Ui.Run(() =>
    {
        var (window, form) = Open(3, 4000);
        Type(window, form.HeightField, "10");
        Assert.Equal((1, 10), form.Result);
        Assert.Equal((1, 10), Shown(form));
    });

    [Fact]
    public Task A_cleared_field_keeps_the_last_size_and_shows_it_again() => Ui.Run(() =>
    {
        var (window, form) = Open(1001, 667);
        Type(window, form.WidthField, "500");
        Type(window, form.WidthField, "");
        form.HeightField.GetVisualDescendants().OfType<TextBox>().Single().Focus();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(form.Result, Shown(form));
    });

    [Fact]
    public Task Without_the_option_the_sides_are_independent_and_turning_it_on_follows_the_last_edit() => Ui.Run(() =>
    {
        var (window, form) = Open(1001, 667);
        form.Keep.IsChecked = false;
        Type(window, form.WidthField, "500");
        Assert.Equal((500, 667), form.Result);
        form.Keep.IsChecked = true;
        Assert.Equal((500, 333), form.Result);
        Assert.Equal((500, 333), Shown(form));
    });

    [Fact]
    public Task Percent_shows_the_pixels_it_will_give() => Ui.Run(() =>
    {
        var (window, form) = Open(1001, 667);
        form.Percent.IsChecked = true;
        Assert.Equal((1001, 667), form.Result);
        Assert.Equal((100, 100), Shown(form));
        Type(window, form.WidthField, "50");
        Assert.Equal((501, 334), form.Result);
        Assert.Contains("501 × 334", form.Summary.Text);
        form.Percent.IsChecked = false;
        Assert.Equal((501, 334), Shown(form));
        Assert.Equal((501, 334), form.Result);
    });
}

public class ThumbnailTests
{
    /// <summary>White, with a 6 pixel black frame well inside.</summary>
    private static Surface Framed()
    {
        var surface = new Surface(1000, 800);
        for (var y = 0; y < 800; y++)
            for (var x = 0; x < 1000; x++)
            {
                var inside = x is >= 205 and < 807 && y is >= 155 and < 647;
                var hole = x is >= 211 and < 801 && y is >= 161 and < 641;
                surface[x, y] = inside && !hole ? new Bgra(0, 0, 0, 255) : new Bgra(255, 255, 255, 255);
            }
        return surface;
    }

    [Theory]
    [InlineData(56, 44)]
    [InlineData(36, 28)]
    public Task A_thin_frame_keeps_all_four_sides(int width, int height) => Ui.Run(() =>
    {
        var small = Thumbnails.Shrink(Framed(), width, height);
        bool Dark(int x, int y) => small[x, y].R < 250;
        var middleRow = Enumerable.Range(0, width).Count(x => Dark(x, height / 2));
        var middleColumn = Enumerable.Range(0, height).Count(y => Dark(width / 2, y));
        Assert.True(middleRow >= 2, $"left and right: {middleRow}");
        Assert.True(middleColumn >= 2, $"top and bottom: {middleColumn}");
    });

    [Fact]
    public Task Transparent_pixels_do_not_darken_the_average() => Ui.Run(() =>
    {
        var surface = new Surface(100, 100);
        for (var y = 0; y < 100; y++)
            for (var x = 0; x < 100; x += 2) surface[x, y] = new Bgra(0, 0, 255, 255);
        var pixel = Thumbnails.Shrink(surface, 10, 10)[5, 5];
        Assert.InRange(pixel.R, 250, 255);
        Assert.InRange(pixel.A, 120, 135);
    });
}
