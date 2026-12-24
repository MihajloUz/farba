using Palitra.Core;

namespace Palitra.Tools.Effects;

internal static class Layers
{
    /// <summary>One straight-alpha color laid over another.</summary>
    public static Bgra Over(Bgra top, Bgra under)
    {
        if (top.A == 255 || under.A == 0) return top;
        if (top.A == 0) return under;
        int below = under.A * (255 - top.A), alpha = top.A * 255 + below;
        byte Mix(byte a, byte b) => (byte)((a * top.A * 255 + b * below + alpha / 2) / alpha);
        return new Bgra(
            Mix(top.B, under.B), Mix(top.G, under.G), Mix(top.R, under.R), (byte)((alpha + 127) / 255));
    }
}
