using Palitra.Core;
using Palitra.Tools.Handles;

namespace Palitra.Tools.Moving;

/// <summary>The coverage inside the box as it was before the move.</summary>
internal sealed class SelectionSnapshot
{
    private readonly byte[] _coverage;
    private readonly RectI _box;

    public SelectionSnapshot(Selection selection, RectI box)
    {
        _box = box;
        _coverage = new byte[box.Width * box.Height];
        for (int y = 0; y < box.Height; y++)
            for (int x = 0; x < box.Width; x++)
                _coverage[y * box.Width + x] = selection.Coverage(box.X + x, box.Y + y);
    }

    /// <summary>Coverage at a position counted from the box's top left corner.</summary>
    public byte this[int x, int y] => _coverage[y * _box.Width + x];

    /// <summary>True when every pixel of the box is fully selected.</summary>
    public bool IsSolid => !_coverage.AsSpan().ContainsAnyExcept((byte)255);

    private struct Sum(SelectionSnapshot snapshot) : Sampler.ISink
    {
        public float Total;

        public void Add(int x, int y, float weight) => Total += snapshot[x, y] * weight;
    }

    /// <summary>Selects the original shape where the transform puts it.</summary>
    public void Apply(Document document, BoxTransform transform, Resampling mode)
    {
        var map = new InverseMap(_box, transform);
        var area = map.Reach.Intersect(new RectI(0, 0, document.Width, document.Height));
        var mask = new SelectionMask(document.Width, document.Height);
        Parallel.For(area.Y, area.Y + area.Height, y =>
        {
            for (int x = area.X; x < area.X + area.Width; x++)
            {
                var (u, v) = map.Source(x, y);
                float edge = map.EdgeCoverage(u, v);
                if (mode == Resampling.Nearest) edge = edge >= 0.5f ? 1 : 0;
                if (edge == 0) continue;
                var sum = new Sum(this);
                Sampler.Visit(u, v, _box.Width, _box.Height, mode, ref sum);
                mask[x, y] = (byte)Math.Clamp(sum.Total * edge + 0.5f, 0, 255);
            }
        });
        document.Select(mask, CombineMode.Replace);
    }
}
