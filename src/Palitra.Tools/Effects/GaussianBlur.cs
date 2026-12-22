using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using Palitra.Core;
using Palitra.Tools.Adjustments;

namespace Palitra.Tools.Effects;

/// <summary>
/// Blurs with a Gaussian whose standard deviation is half the radius. Colors are averaged with
/// alpha multiplied in. Each row is blurred, then each column; small blurs use the Gaussian
/// weights themselves, large ones three box averages, whose cost does not grow with the radius.
/// </summary>
internal sealed class GaussianBlur : IEffect
{
    /// <summary>Columns handled together, so that memory is read along rows.</summary>
    private const int Strip = 16;

    public string Id => "gaussian-blur";
    public string Name => "Gaussian blur";
    public string Menu => "Blurs";
    public IReadOnlyList<AdjustmentSetting> Settings { get; } = [new("radius", "Radius", 0, 200, 2, 1)];
    public AdjustmentParameters Defaults => new SliderValues([new("radius", 2)]);
    public bool HasDialog => true;

    public void Render(EffectRender render, SliderValues values) =>
        Blur(render, values["radius"] / 2, render.Result, share: 1);

    /// <summary>Blurs the render's area into a surface of that size.</summary>
    /// <param name="share">How much of the whole render this is.</param>
    public static void Blur(EffectRender render, double sigma, Surface result, double share)
    {
        var (source, area) = (render.Source, render.Area);
        if (sigma <= 0)
        {
            render.For(area.Height, share, () => 0, (y, _) =>
                source.Row(area.Y + y).Slice(area.X, area.Width).CopyTo(result.Row(y)));
            return;
        }

        var kernel = Kernel.For(sigma);
        int reach = kernel.Reach;
        // The rows the column pass will read. Those off the canvas repeat the first or last.
        int top = Math.Max(0, area.Y - reach), bottom = Math.Min(source.Height, area.Y + area.Height + reach);
        int width = area.Width;
        // Premultiplied pixels after the row pass, at 16 bits so little is lost in between.
        var across = new ulong[bottom - top][];

        int line = width + 2 * reach;
        render.For(bottom - top, share / 2, () => (new Vector128<float>[line], new Vector128<float>[line]), (i, buffers) =>
        {
            var (a, b) = buffers;
            var row = source.Row(top + i);
            for (int x = 0; x < line; x++)
                a[x] = Premultiply(row[Math.Clamp(area.X - reach + x, 0, source.Width - 1)]);
            var blurred = kernel.Apply(a, b);
            var into = across[i] = new ulong[width];
            for (int x = 0; x < width; x++) into[x] = Pack(blurred[reach + x]);
        });

        int column = area.Height + 2 * reach;
        render.For((width + Strip - 1) / Strip, share / 2,
            () => (new Vector128<float>[Strip * column], new Vector128<float>[column]),
            (strip, buffers) =>
            {
                var (columns, spare) = buffers;
                int left = strip * Strip, count = Math.Min(Strip, width - left);
                for (int y = 0; y < column; y++)
                {
                    var row = across[Math.Clamp(area.Y - reach + y, top, bottom - 1) - top];
                    for (int c = 0; c < count; c++) columns[c * column + y] = Unpack(row[left + c]);
                }
                for (int c = 0; c < count; c++)
                {
                    var lane = columns.AsSpan(c * column, column);
                    var blurred = kernel.Apply(lane, spare);
                    if (blurred != lane) blurred.CopyTo(lane);
                }
                // Written row by row, for the same reason as reading.
                for (int y = 0; y < area.Height; y++)
                {
                    var row = result.Row(y).Slice(left, count);
                    for (int c = 0; c < count; c++) row[c] = Unpremultiply(columns[c * column + reach + y]);
                }
            });
    }

    // Alpha stays 0 to 255; colors become their share of it, also 0 to 255.
    private static Vector128<float> Premultiply(Bgra p)
    {
        float share = p.A / 255f;
        return Vector128.Create(p.B * share, p.G * share, p.R * share, p.A);
    }

    private static Bgra Unpremultiply(Vector128<float> v)
    {
        float alpha = v.GetElement(3);
        if (alpha < 0.5f) return default;
        var scale = Vector128.Create(255f / alpha).WithElement(3, 1f);
        var whole = Vector128.ConvertToInt32(
            Vector128.Min(v * scale + Vector128.Create(0.5f), Vector128.Create(255f))).AsUInt32();
        var words = Vector128.Narrow(whole, whole);
        return Unsafe.BitCast<uint, Bgra>(Vector128.Narrow(words, words).AsUInt32().ToScalar());
    }

    private static ulong Pack(Vector128<float> v)
    {
        var scaled = Vector128.ConvertToInt32(Vector128.Min(
            Vector128.Max(v * 257f + Vector128.Create(0.5f), Vector128<float>.Zero), Vector128.Create(65535f))).AsUInt32();
        return Vector128.Narrow(scaled, scaled).AsUInt64().ToScalar();
    }

    private static Vector128<float> Unpack(ulong p) => Vector128.ConvertToSingle(
        Vector128.WidenLower(Vector128.CreateScalar(p).AsUInt16()).AsInt32()) * (1 / 257f);

    /// <summary>One direction of the blur, applied to a line.</summary>
    private sealed class Kernel
    {
        private float[]? _weights;
        private int[] _boxes = [];

        /// <summary>How far a pixel's result reads along the line.</summary>
        public int Reach { get; private init; }

        public static Kernel For(double sigma)
        {
            if (sigma < 2.5)
            {
                int reach = (int)Math.Ceiling(3 * sigma);
                var weights = Enumerable.Range(-reach, 2 * reach + 1)
                    .Select(i => Math.Exp(-i * i / (2 * sigma * sigma))).ToArray();
                double total = weights.Sum();
                return new Kernel { _weights = [.. weights.Select(w => (float)(w / total))], Reach = reach };
            }

            // Three box widths, odd and two apart, whose variances add up to sigma squared.
            const int Passes = 3;
            int narrow = (int)Math.Sqrt(12 * sigma * sigma / Passes + 1);
            if (narrow % 2 == 0) narrow--;
            int narrowPasses = (int)Math.Round(
                (12 * sigma * sigma - Passes * narrow * narrow - 4 * Passes * narrow - 3 * Passes) / (-4.0 * narrow - 4));
            int[] boxes = [.. Enumerable.Range(0, Passes).Select(i => (i < narrowPasses ? narrow : narrow + 2) / 2)];
            return new Kernel { _boxes = boxes, Reach = boxes.Sum() };
        }

        /// <summary>
        /// Blurs the line, using the spare buffer, and returns whichever holds the result. Only
        /// entries at least <see cref="Reach"/> from both ends are meaningful.
        /// </summary>
        public Span<Vector128<float>> Apply(Span<Vector128<float>> line, Span<Vector128<float>> spare)
        {
            spare = spare[..line.Length];
            if (_weights is { } weights)
            {
                for (int i = Reach; i < line.Length - Reach; i++)
                {
                    // The weights are symmetric, so two pixels share each one.
                    var sum = line[i] * weights[Reach];
                    for (int k = 1; k <= Reach; k++) sum += (line[i - k] + line[i + k]) * weights[Reach - k];
                    spare[i] = sum;
                }
                return spare;
            }

            foreach (int radius in _boxes)
            {
                Box(line, spare, radius);
                var swap = line;
                line = spare;
                spare = swap;
            }
            return line;
        }

        /// <summary>A moving average that keeps a running sum; the ends repeat.</summary>
        private static void Box(Span<Vector128<float>> from, Span<Vector128<float>> to, int radius)
        {
            int last = from.Length - 1;
            var sum = from[0] * (radius + 1);
            for (int i = 1; i <= radius; i++) sum += from[Math.Min(i, last)];
            float share = 1f / (2 * radius + 1);
            for (int i = 0; i <= last; i++)
            {
                to[i] = sum * share;
                sum += from[Math.Min(i + radius + 1, last)] - from[Math.Max(i - radius, 0)];
            }
        }
    }
}
