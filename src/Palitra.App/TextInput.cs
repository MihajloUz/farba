using Avalonia.Controls;
using Avalonia.Input;
using Palitra.Core;

namespace Palitra.App;

/// <summary>The keyboard while text is being typed, as docs/contracts.md describes.</summary>
public sealed partial class MainWindow
{
    private ITextTool? Editing => Canvas.Tool is ITextTool { IsEditing: true } tool ? tool : null;

    /// <summary>
    /// True if the key belongs to the text. A letter is left unhandled, so that it still
    /// arrives as text; the editing keys are passed on here.
    /// </summary>
    private bool TextKeyDown(KeyEventArgs e)
    {
        if (Editing is null || (e.KeyModifiers & KeyModifiers.Alt) != 0) return false;
        var ctrl = (e.KeyModifiers & KeyModifiers.Control) != 0;
        var shift = (e.KeyModifiers & KeyModifiers.Shift) != 0;
        TextKey? key = e.Key switch
        {
            Key.Left => TextKey.Left,
            Key.Right => TextKey.Right,
            Key.Up => TextKey.Up,
            Key.Down => TextKey.Down,
            Key.Home => TextKey.Home,
            Key.End => TextKey.End,
            Key.Back => TextKey.Backspace,
            // Shift+Delete is cut.
            Key.Delete when !shift || ctrl => TextKey.Delete,
            Key.Enter => TextKey.Enter,
            _ => null,
        };
        if (key is { } pressed)
        {
            e.Handled = true;
            OnText(tool => tool.KeyPress(pressed, ctrl, shift));
            return true;
        }
        // Ctrl shortcuts, the function keys and Escape keep their meaning.
        return !ctrl && e.Key is not (Key.Escape or Key.Delete or Key.Insert or (>= Key.F1 and <= Key.F12));
    }

    private void OnTextInput(object? sender, TextInputEventArgs e)
    {
        if (_busy || Editing is null || e.Source is TextBox) return;
        var text = new string([.. (e.Text ?? "").Where(c => !char.IsControl(c))]);
        if (text.Length == 0) return;
        e.Handled = true;
        OnText(tool => tool.TypeText(text));
    }

    /// <summary>Cut, copy, paste and select all act on the text being typed, not on the picture.</summary>
    private Task? TextCommand(string id)
    {
        if (Editing is not { } editing || Canvas.Stroking) return null;
        switch (id)
        {
            case "edit.selectAll":
                OnText(tool => tool.KeyPress(TextKey.SelectAll, false, false));
                return Task.CompletedTask;
            case "edit.copy":
                return CopyText(editing, cut: false);
            case "edit.cut":
                return CopyText(editing, cut: true);
            case "edit.paste":
                return PasteText(editing);
            default:
                return null;
        }
    }

    private async Task CopyText(ITextTool editing, bool cut)
    {
        var text = editing.SelectedText;
        if (text.Length == 0) return;
        await _clipboard.SetText(text);
        if (cut && Editing == editing) OnText(tool => tool.KeyPress(TextKey.Delete, false, false));
    }

    private async Task PasteText(ITextTool editing)
    {
        var text = await _clipboard.GetText();
        // The typing may have ended while the clipboard was being read.
        if (text is null || Editing != editing) return;
        OnText(tool => tool.TypeText(text.ReplaceLineEndings("\n")));
    }

    private void OnText(Action<ITextTool> call)
    {
        Canvas.Use(tool => call((ITextTool)tool));
        RefreshSoon();
    }
}
