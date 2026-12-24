using Palitra.Core;
using Palitra.Tools.Adjustments;

namespace Palitra.Tools.Effects;

/// <summary>
/// Each channel becomes the middle value of the square around the pixel, which removes specks
/// and keeps edges sharp. Colors count as often as their alpha, so hidden colors have no say.
/// </summary>
internal sealed class Median : IEffect
{
    public string Id => "median";
    public string Name => "Median";
    public string Menu => "Noise";
    public IReadOnlyList<AdjustmentSetting> Settings { get; } = [new("radius", "Radius", 0, 100, 2, 1)];
    public AdjustmentParameters Defaults => new SliderValues([new("radius", 2)]);
    public bool HasDialog => true;

    public void Render(EffectRender render, SliderValues values)
    {
        var (source, area, result) = (render.Source, render.Area, render.Result);
        int radius = (int)Math.Round(values["radius"]);
        int right = source.Width - 1, bottom = source.Height - 1;

        render.For(area.Height, 1, () => new Window(), (y, window) =>
        {
            var row = result.Row(y);
            int atY = area.Y + y;
            if (radius == 0)
            {
                source.Row(atY).Slice(area.X, area.Width).CopyTo(row);
                return;
            }

            void Column(int x, int sign)
            {
                x = Math.Clamp(x, 0, right);
                for (int dy = -radius; dy <= radius; dy++)
                    window.Count(source[x, Math.Clamp(atY + dy, 0, bottom)], sign);
            }

            // The window slides along the row: one column enters and one leaves.
            window.Clear();
            for (int dx = -radius; dx <= radius; dx++) Column(area.X + dx, 1);
            int half = (2 * radius + 1) * (2 * radius + 1) / 2 + 1;
            for (int x = 0; x < row.Length; x++)
            {
                if (x > 0)
                {
                    Column(area.X + x - radius - 1, -1);
                    Column(area.X + x + radius, 1);
                }
                row[x] = window.Middle(half);
            }
        });
    }

    private sealed class Window
    {
        private readonly Histogram _blue = new(), _green = new(), _red = new(), _alpha = new();
        private int _weight;

        public void Count(Bgra p, int sign)
        {
            _alpha.Add(p.A, sign);
            if (p.A == 0) return;
            int weight = p.A * sign;
            _weight += weight;
            _blue.Add(p.B, weight);
            _green.Add(p.G, weight);
            _red.Add(p.R, weight);
        }

        public Bgra Middle(int half)
        {
            byte alpha = _alpha.Reach(half);
            if (alpha == 0) return default;
            int middle = (_weight + 1) / 2;
            return new Bgra(_blue.Reach(middle), _green.Reach(middle), _red.Reach(middle), alpha);
        }

        public void Clear()
        {
            _blue.Clear();
            _green.Clear();
            _red.Clear();
            _alpha.Clear();
            _weight = 0;
        }
    }

    /// <summary>Counts by value, also summed in sixteens so that a search takes few steps.</summary>
    private sealed class Histogram
    {
        private readonly int[] _fine = new int[256], _coarse = new int[16];

        public void Add(byte value, int count)
        {
            _fine[value] += count;
            _coarse[value >> 4] += count;
        }

        /// <summary>The first value at which the running total reaches the target.</summary>
        public byte Reach(int target)
        {
            int sixteen = 0, total = 0;
            while (total + _coarse[sixteen] < target) total += _coarse[sixteen++];
            int value = sixteen << 4;
            while ((total += _fine[value]) < target) value++;
            return (byte)value;
        }

        public void Clear()
        {
            Array.Clear(_fine);
            Array.Clear(_coarse);
        }
    }
}
