using Avalonia.Media;
using Palitra.App;
using Palitra.Core;
using Xunit;

namespace Palitra.App.Tests;

public class ColorSlotsTests
{
    private readonly ToolContext _context = new(new Document(1, 1));

    [Fact]
    public void HueSurvivesZeroSaturation()
    {
        var slots = new ColorSlots(_context);
        slots.SetHsv(false, new HsvColor(1, 200, 0, 1));
        Assert.Equal(new Bgra(255, 255, 255, 255), _context.Primary);
        Assert.Equal(200, slots.Hsv(false).H);
    }

    [Fact]
    public void HueAndSaturationSurviveZeroValue()
    {
        var slots = new ColorSlots(_context);
        slots.SetHsv(false, new HsvColor(1, 200, .5, 0));
        Assert.Equal(200, slots.Hsv(false).H);
        Assert.Equal(.5, slots.Hsv(false).S);
    }

    [Fact]
    public void AGrayFromOutsideKeepsTheRememberedHue()
    {
        var slots = new ColorSlots(_context);
        _context.Primary = new Bgra(255, 0, 0, 255);   // blue, hue 240
        _ = slots.Hsv(false);
        _context.Primary = new Bgra(128, 128, 128, 255);
        Assert.Equal(240, slots.Hsv(false).H);
        Assert.Equal(0, slots.Hsv(false).S);
    }

    [Fact]
    public void SwappingCarriesTheHueAlong()
    {
        var slots = new ColorSlots(_context);
        slots.SetHsv(false, new HsvColor(1, 200, 0, 0));
        _ = slots.Hsv(true);
        slots.Swap();
        Assert.Equal(200, slots.Hsv(true).H);
        Assert.Equal(new Bgra(0, 0, 0, 255), _context.Secondary);
    }

    [Fact]
    public void ChangingHsvKeepsTheOpacity()
    {
        var slots = new ColorSlots(_context);
        _context.Primary = new Bgra(0, 0, 0, 77);
        slots.SetHsv(false, new HsvColor(1, 0, 1, 1));
        Assert.Equal(new Bgra(0, 0, 255, 77), _context.Primary);
    }

    [Fact]
    public void RepeatedEditsDoNotDrift()
    {
        var slots = new ColorSlots(_context);
        slots.SetHsv(false, new HsvColor(1, 33, .07, .11));
        Assert.Equal(33, slots.Hsv(false).H);
        Assert.Equal(.07, slots.Hsv(false).S);
    }
}

public class ColorPaletteTests
{
    [Fact]
    public void TheDefaultHasNinetySixColorsBlackFirstAndWhiteBelow()
    {
        var colors = ColorPalette.Default();
        Assert.Equal(96, colors.Length);
        Assert.Equal(new Bgra(0, 0, 0, 255), colors[0]);
        Assert.Equal(new Bgra(255, 255, 255, 255), colors[ColorPalette.Columns]);
        Assert.Contains(colors, c => c.A < 255);
        Assert.Contains(new Bgra(0, 0, 255, 255), colors.Take(ColorPalette.Columns));
    }

    [Fact]
    public void TextRoundTripsWithAlpha()
    {
        var colors = ColorPalette.Default();
        colors[5] = new Bgra(0x33, 0x22, 0x11, 0x80);
        var text = ColorPalette.Format(colors);
        Assert.Contains("80112233", text);
        Assert.Equal(colors, ColorPalette.Parse(text));
    }

    [Fact]
    public void ShortFilesAreFilledWithWhiteAndCommentsAreSkipped()
    {
        var colors = ColorPalette.Parse("; a comment\r\nFF000000\r\n\r\n  FFFF0000 ; red\r\n");
        Assert.Equal(96, colors!.Length);
        Assert.Equal(new Bgra(0, 0, 255, 255), colors[1]);
        Assert.Equal(new Bgra(255, 255, 255, 255), colors[2]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("FF00")]
    public void AFileThatIsNotAPaletteIsRefused(string text) => Assert.Null(ColorPalette.Parse(text));
}
