using Avalonia.Media;
using Palitra.Core;

namespace Palitra.App;

/// <summary>
/// The primary and secondary color as hue, saturation and value. A gray has no hue and black has
/// no saturation either, so they are remembered here: a color taken to gray or black and back
/// returns as it was.
/// </summary>
public sealed class ColorSlots(ToolContext context)
{
    private readonly HsvColor?[] _slots = new HsvColor?[2];
    private readonly List<HsvColor> _recent = [];

    public Bgra Color(bool secondary) => secondary ? context.Secondary : context.Primary;

    public HsvColor Hsv(bool secondary)
    {
        var index = secondary ? 1 : 0;
        var color = Color(secondary);
        if (_slots[index] is { } known && Same(known, color)) return known;
        // Looked up by color so that a swap carries the hue along.
        var found = _recent.FindLastIndex(h => Same(h, color));
        var hsv = found >= 0 ? _recent[found] : Convert(color, _slots[index]);
        Remember(index, hsv);
        return hsv;
    }

    /// <summary>Changes hue, saturation and value. Opacity stays as it is.</summary>
    public void SetHsv(bool secondary, HsvColor hsv)
    {
        var rgb = hsv.ToRgb();
        Remember(secondary ? 1 : 0, hsv);
        Set(secondary, new Bgra(rgb.B, rgb.G, rgb.R, Color(secondary).A));
    }

    public void Set(bool secondary, Bgra color)
    {
        if (secondary) context.Secondary = color;
        else context.Primary = color;
    }

    public void Swap()
    {
        _ = (Hsv(false), Hsv(true));
        (context.Primary, context.Secondary) = (context.Secondary, context.Primary);
    }

    private void Remember(int index, HsvColor hsv)
    {
        _slots[index] = hsv;
        _recent.Add(hsv);
        if (_recent.Count > 8) _recent.RemoveAt(0);
    }

    private static bool Same(HsvColor hsv, Bgra color)
    {
        var rgb = hsv.ToRgb();
        return rgb.R == color.R && rgb.G == color.G && rgb.B == color.B;
    }

    private static HsvColor Convert(Bgra color, HsvColor? before)
    {
        var hsv = Avalonia.Media.Color.FromRgb(color.R, color.G, color.B).ToHsv();
        if (before is not { } old) return hsv;
        if (hsv.V == 0) return new HsvColor(1, old.H, old.S, 0);
        return hsv.S == 0 ? new HsvColor(1, old.H, 0, hsv.V) : hsv;
    }
}
