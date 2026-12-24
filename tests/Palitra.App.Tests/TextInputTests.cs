using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Palitra.Core;
using Xunit;

namespace Palitra.App.Tests;

/// <summary>Typing into the text tool through the window's own key and text events.</summary>
public class TextInputTests
{
    private const string Ukrainian = "Ґанок і їжак: щасливі є";

    private sealed class Typist
    {
        public readonly FakeClipboard Clipboard = new();
        public readonly MainWindow Window;
        /// <summary>Keys the window marked handled. A desktop sends no text for those.</summary>
        public readonly List<Key> Swallowed = [];

        public Typist(bool click = true)
        {
            Window = new MainWindow(new Engine(), new FakeDialogs(), Clipboard) { Width = 1200, Height = 800 };
            Window.Show();
            Dispatcher.UIThread.RunJobs();
            Window.AddHandler(InputElement.KeyDownEvent, (_, e) => { if (e.Handled) Swallowed.Add(e.Key); },
                RoutingStrategies.Bubble, handledEventsToo: true);
            Window.Canvas.ZoomTo(1);
            Window.SelectTool("text");
            Dispatcher.UIThread.RunJobs();
            if (click) Click(100, 100);
        }

        public ITextTool Tool => (ITextTool)Window.Canvas.Tool!;

        public void Click(double x, double y)
        {
            var at = Window.Canvas.TranslatePoint(Window.Canvas.Tab!.View.ToView(new Point(x, y)), Window)!.Value;
            Window.MouseDown(at, MouseButton.Left);
            Window.MouseUp(at, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
        }

        public void Press(Key key, KeyModifiers modifiers = KeyModifiers.None)
        {
            Window.KeyPress(key, (RawInputModifiers)modifiers, PhysicalKey.None, null);
            Dispatcher.UIThread.RunJobs();
        }

        public void Type(string text)
        {
            Window.KeyTextInput(text);
            Dispatcher.UIThread.RunJobs();
        }

        /// <summary>Everything typed, read back with the same keys a user has.</summary>
        public string Text()
        {
            Press(Key.A, KeyModifiers.Control);
            Press(Key.C, KeyModifiers.Control);
            Press(Key.End, KeyModifiers.Control);
            return Clipboard.Text ?? "";
        }

        public Bgra[] Picture() =>
            [.. Enumerable.Range(0, Window.ActiveDocument.Height)
                .SelectMany(y => Window.ActiveDocument.Layers[0].Surface.Row(y).ToArray())];
    }

    [Fact]
    public Task Ukrainian_text_arrives_as_typed() => Ui.Run(() =>
    {
        var typist = new Typist();
        var before = typist.Picture();

        foreach (var letter in Ukrainian) typist.Type(letter.ToString());

        Assert.NotEqual(before, typist.Picture());
        Assert.Equal(Ukrainian, typist.Text());
    });

    [Theory]
    [InlineData(Key.B, "b")]
    [InlineData(Key.X, "x")]
    [InlineData(Key.C, "c")]
    [InlineData(Key.A, "a")]
    [InlineData(Key.Space, " ")]
    [InlineData(Key.OemOpenBrackets, "[")]
    [InlineData(Key.OemComma, ",")]
    public Task A_single_key_shortcut_types_instead(Key key, string letter) => Ui.Run(() =>
    {
        var typist = new Typist();
        var context = typist.Window.Context;
        var settings = (context.Primary, context.BrushSize, context.StartCap, context.ShapeKind);

        typist.Press(key);
        typist.Type(letter);

        Assert.Equal("text", typist.Window.ToolId);
        Assert.Equal(settings, (context.Primary, context.BrushSize, context.StartCap, context.ShapeKind));
        Assert.False(typist.Window.Canvas.SpaceHeld);
        Assert.Empty(typist.Swallowed);
        Assert.Equal(letter, typist.Text());
    });

    [Fact]
    public Task Editing_keys_work_on_the_text() => Ui.Run(() =>
    {
        var typist = new Typist();
        typist.Type("one two");

        typist.Press(Key.Enter);
        typist.Type("three!");
        typist.Press(Key.Back);
        typist.Press(Key.Home);
        typist.Press(Key.Delete);
        typist.Press(Key.Up);
        typist.Press(Key.End);
        typist.Press(Key.Left, KeyModifiers.Control);
        typist.Press(Key.Left);
        typist.Press(Key.Right, KeyModifiers.Shift);
        typist.Type("_");

        Assert.Equal("one_two\nhree", typist.Text());
        Assert.True(typist.Tool.IsEditing);
    });

    [Fact]
    public Task The_delete_keys_leave_the_selection_alone() => Ui.Run(() =>
    {
        var typist = new Typist();
        var before = typist.Picture();
        typist.Window.ActiveDocument.SelectAll();
        typist.Click(100, 100);
        typist.Type("ab");

        typist.Press(Key.Back);
        typist.Press(Key.Back);
        typist.Press(Key.Delete);

        Assert.Equal(before, typist.Picture());
        Assert.True(typist.Tool.IsEditing);
    });

    [Fact]
    public Task Copy_cut_and_paste_move_text() => Ui.Run(() =>
    {
        var typist = new Typist();
        typist.Type("ab");

        typist.Press(Key.A, KeyModifiers.Control);
        typist.Press(Key.X, KeyModifiers.Control);
        Assert.Equal("ab", typist.Clipboard.Text);
        typist.Press(Key.V, KeyModifiers.Control);
        typist.Press(Key.Insert, KeyModifiers.Shift);

        Assert.Equal("abab", typist.Text());
        Assert.Null(typist.Clipboard.Content);
    });

    [Fact]
    public Task The_edit_menu_copies_text_and_keeps_typing_open() => Ui.Run(() =>
    {
        var typist = new Typist();
        typist.Type("ab");

        typist.Window.Run("edit.selectAll");
        typist.Window.Run("edit.copy");
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("ab", typist.Clipboard.Text);
        Assert.True(typist.Tool.IsEditing);
    });

    [Fact]
    public Task Change_a_setting_finish_and_undo() => Ui.Run(() =>
    {
        var typist = new Typist(click: false);
        var before = typist.Picture();
        typist.Click(100, 100);
        typist.Type("Привіт");
        var typed = typist.Picture();

        typist.Window.Context.FontSize = 48;
        Dispatcher.UIThread.RunJobs();
        Assert.NotEqual(typed, typist.Picture());

        typist.Press(Key.Escape);
        Assert.False(typist.Window.FinishButton.IsVisible);
        Assert.Equal("Text", typist.Window.ActiveDocument.History.Entries[^1].Name);
        typist.Press(Key.Z, KeyModifiers.Control);
        Assert.Equal(before, typist.Picture());
    });

    [Fact]
    public Task Undo_while_typing_drops_the_whole_text() => Ui.Run(() =>
    {
        var typist = new Typist(click: false);
        var before = typist.Picture();
        typist.Click(100, 100);
        typist.Type("abc");

        typist.Press(Key.Z, KeyModifiers.Control);

        Assert.False(typist.Tool.IsEditing);
        Assert.Equal(before, typist.Picture());
    });

    [Fact]
    public Task Letters_switch_tools_again_after_finishing() => Ui.Run(() =>
    {
        var typist = new Typist();
        typist.Type("a");
        typist.Press(Key.Escape);

        typist.Press(Key.B);

        Assert.Equal("brush", typist.Window.ToolId);
    });

    [Fact]
    public Task Typing_in_the_size_box_stays_there_until_the_canvas_is_clicked() => Ui.Run(() =>
    {
        var typist = new Typist();
        typist.Type("a");
        var box = typist.Window.OptionControls.SelectMany(c => c.GetSelfAndVisualDescendants().OfType<NumericUpDown>()).Single()
            .GetVisualDescendants().OfType<TextBox>().Single();
        box.Focus();

        typist.Type("9");
        typist.Press(Key.Left);
        typist.Click(101, 101);
        typist.Type("b");

        Assert.DoesNotContain('9', typist.Text());
        Assert.Equal(2, typist.Text().Length);
    });

    [Fact]
    public Task The_options_are_those_of_text() => Ui.Run(() =>
    {
        var window = new Typist().Window;

        var names = window.OptionControls.Select(c => ((Border)c).Child!).Select(c => c is CheckBox box
            ? (string)box.Content!
            : ((TextBlock)((StackPanel)c).Children[0]).Text!);

        Assert.Equal(["Font", "Size", "Bold", "Italic", "Underline", "Strikeout", "Align", "Antialias", "Blend"], names);
    });
}
