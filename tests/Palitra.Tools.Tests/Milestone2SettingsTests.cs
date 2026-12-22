using Palitra.Core;
using Xunit;

namespace Palitra.Tools.Tests;

public class Milestone2SettingsTests
{
    public static TheoryData<string, Action<ToolContext>> Changes => new()
    {
        { "ShapeKind", c => c.ShapeKind = ShapeKind.Heart },
        { "ShapeStyle", c => c.ShapeStyle = ShapeStyle.Both },
        { "CornerRadius", c => c.CornerRadius = 25 },
        { "LineDash", c => c.LineDash = LineDash.Dot },
        { "CurveType", c => c.CurveType = CurveType.Bezier },
        { "StartCap", c => c.StartCap = LineCap.Arrow },
        { "EndCap", c => c.EndCap = LineCap.Round },
        { "FontFamily", c => c.FontFamily = "Serif" },
        { "FontSize", c => c.FontSize = 40 },
        { "Bold", c => c.Bold = true },
        { "Italic", c => c.Italic = true },
        { "Underline", c => c.Underline = true },
        { "Strikeout", c => c.Strikeout = true },
        { "TextAlign", c => c.TextAlign = TextAlign.Right },
        { "GradientShape", c => c.GradientShape = GradientShape.Conical },
        { "GradientRepeat", c => c.GradientRepeat = GradientRepeat.Mirror },
        { "GradientChannel", c => c.GradientChannel = GradientChannel.Transparency },
        { "RecolorSampling", c => c.RecolorSampling = RecolorSampling.SecondaryColor },
    };

    [Theory]
    [MemberData(nameof(Changes))]
    public void Each_setting_announces_a_change_once(string name, Action<ToolContext> change)
    {
        var context = new ToolContext(new Document(4, 4));
        int raised = 0;
        context.SettingsChanged += () => raised++;

        change(context);
        change(context);

        Assert.True(raised == 1, $"{name} raised {raised} times");
    }
}
