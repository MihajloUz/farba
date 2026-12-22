using Palitra.Core;
using Palitra.Tools.Vector;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

public class TextToolTests
{
    private readonly Canvas _canvas = new(300, 120);
    private readonly TextTool _tool;

    public TextToolTests()
    {
        _canvas.Context.FontSize = 24;
        _tool = new TextTool(_canvas.Context);
    }

    private static ToolInput Press(double x, double y, bool secondary = false, bool shift = false) =>
        new(x, y, secondary, false, shift, false, 1);

    private void Click(double x, double y, bool secondary = false, bool shift = false)
    {
        _tool.PointerDown(Press(x, y, secondary, shift));
        _tool.PointerUp(Press(x, y, secondary, shift));
    }

    private void Start(string text = "")
    {
        Click(20, 30);
        _tool.TypeText(text);
    }

    private void Key(TextKey key, bool ctrl = false, bool shift = false) => _tool.KeyPress(key, ctrl, shift);

    private string Text()
    {
        Key(TextKey.SelectAll);
        return _tool.SelectedText;
    }

    private int Inked() => _canvas.Count(p => p.A > 0);

    private double CaretX => _tool.Overlay!.Caret!.Value.Top.X;

    [Fact]
    public void Typing_draws_live_and_finish_makes_one_step()
    {
        Assert.False(_tool.IsEditing);
        Start("Hi");

        Assert.True(_tool.IsEditing);
        Assert.True(Inked() > 0);
        Assert.Equal(0, _canvas.Edits);

        _tool.Finish();

        Assert.False(_tool.IsEditing);
        Assert.Equal(1, _canvas.Edits);
        _canvas.Document.History.Undo();
        Assert.Equal(0, Inked());
    }

    [Fact]
    public void Cancel_restores_and_an_empty_block_leaves_no_step()
    {
        Start("gone");
        _tool.Cancel();
        Assert.Equal(0, Inked());

        Start();
        _tool.Finish();

        Assert.Equal(0, _canvas.Edits);
    }

    [Fact]
    public void The_click_button_picks_the_color_and_color_changes_apply()
    {
        Click(20, 30, secondary: true);
        _tool.TypeText("W");
        Assert.True(_canvas.Count(p => p == Red) > 0);

        _canvas.Context.Secondary = Black;

        Assert.Equal(0, _canvas.Count(p => p == Red));
        Assert.True(_canvas.Count(p => p == Black) > 0);
    }

    [Theory]
    [InlineData("і", "ї")]
    [InlineData("г", "ґ")]
    [InlineData("е", "є")]
    [InlineData("ь", "'")]
    public void Ukrainian_letters_are_drawn_each_in_its_own_shape(string first, string second)
    {
        _canvas.Context.FontSize = 60;
        Bgra[] Render(string s)
        {
            Start(s);
            var pixels = _canvas.Pixels();
            _tool.Cancel();
            return pixels;
        }

        var a = Render(first);
        var b = Render(second);
        var missing = Render("\u0378"); // unassigned: whatever a missing glyph looks like

        Assert.NotEqual(a, b);
        Assert.NotEqual(a, missing);
        Assert.NotEqual(b, missing);
    }

    [Theory]
    [InlineData("й")]                 // letter and combining mark
    [InlineData("👍🏽")]               // emoji with a skin tone
    [InlineData("👨‍👩‍👧")]             // family joined into one character
    [InlineData("é")]
    public void Deleting_and_moving_take_whole_visible_characters(string cluster)
    {
        Start("a" + cluster + "b");

        Key(TextKey.Left);
        Key(TextKey.Backspace);
        Assert.Equal("ab", Text());

        Key(TextKey.End);
        _tool.TypeText(cluster);
        Key(TextKey.Left);
        Key(TextKey.Delete);
        Assert.Equal("ab", Text());
    }

    [Fact]
    public void Ctrl_moves_by_word_and_keeps_apostrophes_inside_words()
    {
        Start("у мене п'ять, їжаків");

        Key(TextKey.Left, ctrl: true);
        Key(TextKey.Left, ctrl: true);
        Key(TextKey.End, shift: true);
        Assert.Equal("п'ять, їжаків", _tool.SelectedText);

        Key(TextKey.Home);
        Key(TextKey.Right, ctrl: true);
        Key(TextKey.Right, ctrl: true, shift: true);
        Assert.Equal("мене ", _tool.SelectedText);
    }

    [Fact]
    public void Shift_extends_and_typing_replaces_the_selection()
    {
        Start("abcd");
        Key(TextKey.Left, shift: true);
        Key(TextKey.Left, shift: true);
        Assert.Equal("cd", _tool.SelectedText);

        _tool.TypeText("x\r\ny");

        Assert.Equal("abx\ny", Text());
    }

    [Fact]
    public void Enter_and_vertical_arrows_work_on_lines()
    {
        Start("abc");
        double first = _tool.Overlay!.Caret!.Value.Top.Y;
        Key(TextKey.Enter);
        _tool.TypeText("abc");
        Assert.True(_tool.Overlay!.Caret!.Value.Top.Y > first + 10);

        Key(TextKey.Up);
        _tool.TypeText("!");

        Assert.Equal("abc!\nabc", Text());
    }

    [Fact]
    public void Clicking_in_the_text_places_the_caret_and_dragging_selects()
    {
        Start("iiiiWWWW");
        double end = CaretX;
        Key(TextKey.Home);
        double start = CaretX;
        double y = _tool.Overlay!.Caret!.Value.Top.Y + 10;

        Click(end - 0.5, y);
        Assert.Equal(end, CaretX, 3);

        _tool.PointerDown(Press(start, y));
        _tool.PointerMove(Press(end + 5, y));
        _tool.PointerUp(Press(end + 5, y));

        Assert.Equal("iiiiWWWW", _tool.SelectedText);
        Assert.Single(_tool.Overlay!.Highlights);
    }

    [Theory]
    [InlineData(TextAlign.Left, 1)]
    [InlineData(TextAlign.Center, 0)]
    [InlineData(TextAlign.Right, -1)]
    public void Alignment_is_about_the_clicked_point(TextAlign align, int side)
    {
        _canvas.Context.TextAlign = align;
        Click(150, 30);
        _tool.TypeText("WWWW");

        var columns = Enumerable.Range(0, 300)
            .Where(x => Enumerable.Range(0, 120).Any(y => _canvas.Surface[x, y].A > 0)).ToList();
        double middle = (columns[0] + columns[^1]) / 2.0;
        Assert.Equal(side, Math.Abs(middle - 150) < 3 ? 0 : Math.Sign(middle - 150));
    }

    [Fact]
    public void Underline_and_size_change_the_live_text()
    {
        Start("ooo");
        int plain = Inked();

        _canvas.Context.Underline = true;
        int underlined = Inked();
        _canvas.Context.FontSize = 40;

        Assert.True(underlined > plain);
        Assert.True(Inked() > underlined);
    }

    [Fact]
    public void Move_handle_drags_the_block()
    {
        Start("WW");
        var caret = _tool.Overlay!.Caret!.Value.Top;
        var handle = Assert.Single(_tool.Overlay!.Handles);

        _tool.PointerDown(Press(handle.X, handle.Y));
        _tool.PointerMove(Press(handle.X + 50, handle.Y + 20));
        _tool.PointerUp(Press(handle.X + 50, handle.Y + 20));

        var moved = _tool.Overlay!.Caret!.Value.Top;
        Assert.Equal(caret.X + 50, moved.X, 3);
        Assert.Equal(caret.Y + 20, moved.Y, 3);
    }

    [Fact]
    public void Clicking_elsewhere_commits_and_starts_a_new_block()
    {
        Start("one");

        Click(200, 100);
        _tool.TypeText("two");

        Assert.Equal(1, _canvas.Edits);
        Assert.Equal("two", Text());
    }

    [Fact]
    public void A_font_that_is_not_installed_falls_back_without_error()
    {
        _canvas.Context.FontFamily = "No Such Font 9000";

        Start("text");

        Assert.True(Inked() > 0);
        Assert.NotEmpty(TextTool.FontFamilies);
    }

    [Fact]
    public void A_skin_tone_the_font_cannot_draw_leaves_no_box()
    {
        Bgra[] Render(string s)
        {
            Start(s + "a");
            var pixels = _canvas.Pixels();
            _tool.Cancel();
            return pixels;
        }

        // Skia draws no shaped emoji here, so the tone is left off and the hand stays.
        Assert.Equal(Render("👍"), Render("👍🏽"));
    }

    // Letter plus separate mark, as macOS often stores й and ї.
    [Theory]
    [InlineData("\u0438\u0306", "й")]
    [InlineData("\u0456\u0308", "ї")]
    [InlineData("\u0418\u0306", "Й")]
    [InlineData("\u0406\u0308", "Ї")]
    public void Pasted_decomposed_letters_become_one_letter(string decomposed, string composed)
    {
        Start("а" + decomposed + "б");

        Assert.Equal("а" + composed + "б", Text());
    }

    [Fact]
    public void A_mark_typed_after_its_letter_joins_it()
    {
        Start("\u0438");
        _tool.TypeText("\u0306");

        Assert.Equal("й", Text());
        Key(TextKey.End);
        _tool.TypeText("й");
        Key(TextKey.Left);
        _tool.TypeText("!");
        Assert.Equal("й!й", Text());
    }

    [Theory]
    [InlineData("\uD800")] // half of an emoji
    [InlineData("\uFFFE")]
    public void Broken_input_does_not_throw(string broken)
    {
        Start("a" + broken + "b");

        Assert.StartsWith("a", Text());
    }

    // Looking a fallback font up for every character took over 300 ms a key here.
    [Fact]
    public void Typing_in_a_long_text_that_needs_another_font_stays_quick()
    {
        Start(string.Concat(Enumerable.Repeat("中文字体测试换行好的\n", 50)));
        var clock = new System.Diagnostics.Stopwatch();
        var times = new List<double>();
        for (int i = 0; i < 7; i++)
        {
            clock.Restart();
            _tool.TypeText("中");
            times.Add(clock.Elapsed.TotalMilliseconds);
        }
        times.Sort();

        Assert.True(times[3] < 150, $"{times[3]:F0} ms a key");
    }

    [Fact]
    public void A_click_alone_starts_no_edit()
    {
        Click(20, 30);

        Assert.False(_canvas.Document.History.CanUndo);
    }

    // Redo cancels any pending edit, which left the text tool holding a dead one.
    [Fact]
    public void Redo_between_the_click_and_the_first_letter_is_kept()
    {
        Start("one");
        _tool.Finish();
        var withOne = _canvas.Pixels();
        _canvas.Document.History.Undo();

        Click(200, 90);
        _canvas.Document.History.Redo();
        _tool.TypeText("two");
        _tool.Cancel();

        Assert.Equal(withOne, _canvas.Pixels());
    }

    // With an emoji font the tone has a glyph of its own, a colored square.
    [Fact]
    public void A_skin_tone_is_left_off_even_when_the_font_has_it()
    {
        var family = TextTool.FontFamilies.FirstOrDefault(f =>
        {
            using var face = SkiaSharp.SKTypeface.FromFamilyName(f);
            using var font = new SkiaSharp.SKFont(face);
            return font.ContainsGlyph(0x1F44D) && font.ContainsGlyph(0x1F3FD);
        });
        Assert.SkipWhen(family is null, "no installed font has emoji skin tones");
        _canvas.Context.FontFamily = family!;
        Bgra[] Render(string s)
        {
            Start(s + "a");
            var pixels = _canvas.Pixels();
            _tool.Cancel();
            return pixels;
        }

        Assert.Equal(Render("\U0001F44D"), Render("\U0001F44D\U0001F3FD"));
    }

    // Stress marks, common in Ukrainian dictionaries, have no combined letter.
    [Theory]
    [InlineData("\u0430")] // small а
    [InlineData("\u043E")] // small о
    [InlineData("\u0410")] // capital А
    [InlineData("\u0423")] // capital У
    public void A_stress_mark_sits_above_the_middle_of_its_letter(string letter)
    {
        _canvas.Context.FontSize = 60;
        List<(int X, int Y)> Ink(string s)
        {
            Click(100, 70);
            _tool.TypeText(s);
            var found = new List<(int, int)>();
            for (int y = 0; y < 120; y++)
                for (int x = 0; x < 300; x++)
                    if (_canvas.Surface[x, y].A > 96) found.Add((x, y));
            _tool.Cancel();
            return found;
        }

        var bare = Ink(letter);
        var mark = Ink(letter + "\u0301").Except(bare).ToList();

        Assert.NotEmpty(mark);
        double middle = (bare.Min(p => p.X) + bare.Max(p => p.X)) / 2.0;
        Assert.InRange((mark.Min(p => p.X) + mark.Max(p => p.X)) / 2.0, middle - 5, middle + 5);
        Assert.True(mark.Max(p => p.Y) < bare.Min(p => p.Y), "the mark runs into the letter");
    }

    // Each step back used to read the text from its start: seconds in a very long word.
    [Fact]
    public void Word_jumps_stay_quick_in_a_very_long_word()
    {
        Start(new string('a', 8000));
        var clock = System.Diagnostics.Stopwatch.StartNew();

        Key(TextKey.Left, ctrl: true);
        Key(TextKey.Right, ctrl: true);
        Key(TextKey.Left, ctrl: true, shift: true);

        Assert.True(clock.Elapsed.TotalMilliseconds < 500, $"{clock.Elapsed.TotalMilliseconds:F0} ms");
        Assert.Equal(8000, _tool.SelectedText.Length);
    }
}
