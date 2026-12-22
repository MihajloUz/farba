using Palitra.Core;
using Palitra.Tools.Selecting;
using Xunit;

namespace Palitra.Tools.Tests;

public class PolygonReferenceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Random_lasso_shapes_match_point_sampling(bool antialias)
    {
        var random = new Random(11);
        for (int round = 0; round < 40; round++)
        {
            var document = new Document(30, 20);
            var tool = new LassoSelectTool(new ToolContext(document) { SelectionAntialias = antialias });
            var points = Enumerable.Range(0, 7)
                .Select(_ => (X: random.NextDouble() * 40 - 5, Y: random.NextDouble() * 30 - 5))
                .ToArray();
            tool.PointerDown(new(points[0].X, points[0].Y, false, false, false, false, 1));
            foreach (var p in points[1..]) tool.PointerMove(new(p.X, p.Y, false, false, false, false, 1));
            var path = tool.Overlay!.Outline.ToArray();
            tool.PointerUp(new(points[^1].X, points[^1].Y, false, false, false, false, 1));

            bool Inside(double x, double y)
            {
                bool inside = false;
                for (int i = 0, j = path.Length - 1; i < path.Length; j = i++)
                    if ((path[i].Y > y) != (path[j].Y > y)
                        && x < (path[j].X - path[i].X) * (y - path[i].Y) / (path[j].Y - path[i].Y) + path[i].X)
                        inside = !inside;
                return inside;
            }

            for (int y = 0; y < 20; y++)
                for (int x = 0; x < 30; x++)
                {
                    int actual = document.Selection.IsEmpty ? 0 : document.Selection.Coverage(x, y);
                    if (!antialias)
                    {
                        Assert.Equal(Inside(x + 0.5, y + 0.5) ? 255 : 0, actual);
                        continue;
                    }
                    // Four sample rows, exact across: compare with a fine grid on the same rows.
                    int hits = 0;
                    for (int s = 0; s < 4; s++)
                        for (int i = 0; i < 256; i++)
                            if (Inside(x + (i + 0.5) / 256, y + (s + 0.5) / 4)) hits++;
                    Assert.InRange(actual, hits / 4 - 3, hits / 4 + 3);
                }
        }
    }
}
