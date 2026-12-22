using SkiaSharp;

namespace Palitra.Tools.Vector;

/// <summary>
/// The typefaces one family setting leads to. Finding an installed font for a character is
/// slow, so each answer is kept until the family changes.
/// </summary>
internal sealed class FontCache
{
    private readonly Dictionary<(int Weight, SKFontStyleSlant Slant), SKTypeface> _chosen = [];
    private readonly Dictionary<(int Rune, int Weight, SKFontStyleSlant Slant), SKTypeface?> _fallbacks = [];
    // One object per installed face, however many characters lead to it.
    private readonly Dictionary<(string Family, int Weight, SKFontStyleSlant Slant), SKTypeface> _faces = [];
    private string _family = "";

    /// <summary>How often the installed fonts have been searched.</summary>
    public int Searches { get; private set; }

    /// <summary>The named family, or the system default when it is not installed.</summary>
    public SKTypeface Chosen(string family, SKFontStyle style)
    {
        if (family != _family)
        {
            _family = family;
            _chosen.Clear();
            _fallbacks.Clear();
            _faces.Clear();
        }
        var key = (style.Weight, style.Slant);
        if (_chosen.TryGetValue(key, out var face)) return face;
        bool installed = family.Length > 0
            && TextTool.FontFamilies.Contains(family, StringComparer.OrdinalIgnoreCase);
        face = SKTypeface.FromFamilyName(installed ? family : null, style) ?? SKTypeface.Default;
        return _chosen[key] = Shared(face);
    }

    /// <summary>An installed typeface that has the character, or null when none does.</summary>
    public SKTypeface? Fallback(int rune, SKFontStyle style)
    {
        var key = (rune, style.Weight, style.Slant);
        if (_fallbacks.TryGetValue(key, out var face)) return face;
        Searches++;
        face = SKFontManager.Default.MatchCharacter(null, style, null, rune);
        return _fallbacks[key] = face is null ? null : Shared(face);
    }

    private SKTypeface Shared(SKTypeface face)
    {
        var key = (face.FamilyName, face.FontStyle.Weight, face.FontStyle.Slant);
        if (_faces.TryGetValue(key, out var known)) return known;
        return _faces[key] = face;
    }
}
