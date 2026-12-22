using System.Globalization;
using System.Text;
using Palitra.Core;

namespace Palitra.Tools.Vector;

/// <summary>
/// Typed text with a caret and a selection. Positions always sit between visible characters
/// (grapheme clusters), so accents and emoji are never split.
/// </summary>
internal sealed class TextBuffer
{
    public string Text { get; private set; } = "";
    public int Caret { get; private set; }
    /// <summary>The other end of the selection; equal to the caret without one.</summary>
    public int Anchor { get; private set; }

    public int SelectionStart => Math.Min(Caret, Anchor);
    public int SelectionEnd => Math.Max(Caret, Anchor);
    public string Selected => Text[SelectionStart..SelectionEnd];

    public void Insert(string typed)
    {
        // Broken surrogate pairs come out of EnumerateRunes as replacement characters.
        var clean = new StringBuilder();
        foreach (var rune in typed.ReplaceLineEndings("\n").EnumerateRunes())
        {
            if (rune.Value == '\t') clean.Append("    ");
            else if (rune.Value is 0xFFFE or 0xFFFF) continue;
            else if (rune.Value == '\n' || !Rune.IsControl(rune)) clean.Append(rune.ToString());
        }
        // Composed form, so that a letter and its mark become one letter where one exists.
        // The mark may arrive on its own, after its letter.
        string head = (Text[..SelectionStart] + clean).Normalize(NormalizationForm.FormC);
        Text = (head + Text[SelectionEnd..]).Normalize(NormalizationForm.FormC);
        // A typed mark can also join the character after it.
        Caret = Anchor = Snap(Math.Min(head.Length, Text.Length));
    }

    public void MoveTo(int position, bool extend)
    {
        Caret = Snap(Math.Clamp(position, 0, Text.Length));
        if (!extend) Anchor = Caret;
    }

    public void SelectAll() => (Anchor, Caret) = (0, Text.Length);

    public void Delete(bool forward, bool word)
    {
        if (Caret == Anchor)
            Anchor = word ? (forward ? NextWord(Caret) : PreviousWord(Caret))
                : forward ? Next(Caret) : Previous(Caret);
        Insert("");
    }

    public int Next(int position) =>
        position >= Text.Length ? Text.Length : position + StringInfo.GetNextTextElementLength(Text, position);

    public int Previous(int position) => Boundaries().LastOrDefault(b => b < position);

    public int LineStart(int position) => position == 0 ? 0 : Text.LastIndexOf('\n', position - 1) + 1;

    public int LineEnd(int position)
    {
        int end = Text.IndexOf('\n', position);
        return end < 0 ? Text.Length : end;
    }

    /// <summary>The start of the next word, past any space and punctuation.</summary>
    public int NextWord(int position)
    {
        while (position < Text.Length && IsWord(position)) position = Next(position);
        while (position < Text.Length && !IsWord(position)) position = Next(position);
        return position;
    }

    public int PreviousWord(int position)
    {
        while (position > 0 && !IsWord(Previous(position))) position = Previous(position);
        while (position > 0 && IsWord(Previous(position))) position = Previous(position);
        return position;
    }

    private bool IsWord(int position)
    {
        if (char.IsLetterOrDigit(Text, position)) return true;
        // An apostrophe between letters is part of the word, as in Ukrainian.
        return Text[position] is '\'' or '\u2019' or '\u02BC'
            && position > 0 && position + 1 < Text.Length
            && char.IsLetter(Text, position - 1) && char.IsLetter(Text, position + 1);
    }

    private IEnumerable<int> Boundaries()
    {
        for (int i = 0; i < Text.Length; i = Next(i)) yield return i;
        yield return Text.Length;
    }

    /// <summary>The first boundary at or after a position.</summary>
    private int Snap(int position) => Boundaries().First(b => b >= position);
}
