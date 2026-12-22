using Palitra.Core;
using Palitra.Tools.Adjustments;
using Xunit;
using static Palitra.Tools.Tests.MoveHelpers;

namespace Palitra.Tools.Tests;

public class AdjustmentSessionTests
{
    private static IAdjustment Find(string id) => AdjustmentCatalog.All.Single(a => a.Id == id);

    private static SliderValues Sliders(IAdjustment a, string id, double value) => ((SliderValues)a.Defaults).With(id, value);

    /// <summary>A 4x1 layer: three opaque grays and one half transparent pixel.</summary>
    private static Document Setup()
    {
        var d = new Document(4, 1);
        var row = d.Layers[0].Surface.Row(0);
        row[0] = row[1] = row[2] = new Bgra(100, 100, 100, 255);
        row[3] = new Bgra(10, 20, 30, 128);
        return d;
    }

    private static Bgra[] Layer(Document d) => Snapshot(d.Layers[d.ActiveLayerIndex].Surface);

    [Fact]
    public void Starting_applies_the_defaults_and_Finish_is_one_undo_step()
    {
        var d = Setup();
        var before = Layer(d);
        var session = new AdjustmentSession(d, Find("invert-colors"));

        Assert.Equal(new Bgra(155, 155, 155, 255), Layer(d)[0]);
        Assert.Empty(d.History.Entries);
        session.Finish();

        Assert.False(session.IsActive);
        Assert.Equal("Invert colors", Assert.Single(d.History.Entries).Name);
        d.History.Undo();
        Assert.Equal(before, Layer(d));
    }

    [Fact]
    public void Each_setting_change_starts_from_the_original_pixels()
    {
        var d = Setup();
        var a = Find("brightness-contrast");
        using var session = new AdjustmentSession(d, a);

        session.Parameters = Sliders(a, "brightness", 20);
        session.Parameters = Sliders(a, "brightness", 20);

        Assert.Equal(151, Layer(d)[0].R);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cancel_and_Dispose_restore_exactly(bool dispose)
    {
        var d = Setup();
        var before = Layer(d);
        var session = new AdjustmentSession(d, Find("invert-colors"));
        if (dispose) session.Dispose();
        else session.Cancel();

        Assert.Equal(before, Layer(d));
        Assert.Empty(d.History.Entries);
        Assert.False(session.IsActive);
    }

    [Fact]
    public void Finishing_without_a_changed_pixel_adds_no_entry()
    {
        var d = Setup();
        new AdjustmentSession(d, Find("brightness-contrast")).Finish();
        Assert.Empty(d.History.Entries);
        Assert.False(d.IsDirty);
    }

    [Theory]
    [InlineData("undo")]
    [InlineData("second edit")]
    public void A_session_ended_from_outside_ignores_later_calls(string how)
    {
        var d = Setup();
        var before = Layer(d);
        var a = Find("brightness-contrast");
        var session = new AdjustmentSession(d, a);
        session.Parameters = Sliders(a, "brightness", 20);

        if (how == "undo") d.History.Undo();
        else d.BeginEdit("Other").Dispose();

        Assert.False(session.IsActive);
        session.Parameters = Sliders(a, "brightness", 80);
        session.Finish();
        session.Cancel();
        session.Dispose();
        Assert.Equal(before, Layer(d));
        Assert.Empty(d.History.Entries);
    }

    [Fact]
    public void A_partial_selection_mixes_by_coverage_and_leaves_the_rest()
    {
        var d = Setup();
        var mask = new SelectionMask(4, 1);
        mask[1, 0] = 255;
        mask[2, 0] = 51;
        d.Select(mask, CombineMode.Replace);

        new AdjustmentSession(d, Find("invert-colors")).Finish();

        var row = Layer(d);
        Assert.Equal(100, row[0].R);
        Assert.Equal(155, row[1].R);
        Assert.Equal(111, row[2].R); // a fifth of the way from 100 to 155
        Assert.Equal(new Bgra(10, 20, 30, 128), row[3]);
    }

    [Fact]
    public void Alpha_stays_and_transparent_pixels_stay_transparent()
    {
        var d = Setup();
        d.Layers[0].Surface[0, 0] = default;
        new AdjustmentSession(d, Find("invert-colors")).Finish();

        Assert.Equal(0, Layer(d)[0].A);
        Assert.Equal(new Bgra(245, 235, 225, 128), Layer(d)[3]);
    }

    [Fact]
    public void Only_the_active_layer_changes()
    {
        var d = Setup();
        d.DuplicateLayer(0);
        var bottom = Snapshot(d.Layers[0].Surface);
        new AdjustmentSession(d, Find("invert-colors")).Finish();
        Assert.Equal(bottom, Snapshot(d.Layers[0].Surface));
    }

    [Fact]
    public void The_histogram_counts_selected_visible_pixels_of_the_original()
    {
        var d = Setup();
        d.Layers[0].Surface[1, 0] = default;
        using var session = new AdjustmentSession(d, Find("invert-colors"));

        Assert.Equal(2, session.Histogram.Red[100]);
        Assert.Equal(1, session.Histogram.Red[30]);
        Assert.Equal(1, session.Histogram.Green[20]);
        Assert.Equal(1, session.Histogram.Blue[10]);
        // 0.299 * 30 + 0.587 * 20 + 0.114 * 10 = 21.85
        Assert.Equal(1, session.Histogram.Luminosity[22]);
        Assert.Equal(3, session.Histogram.Red.Sum());
    }
}

public class BrightnessContrastTests
{
    private static readonly IAdjustment Adjustment = AdjustmentCatalog.All.Single(a => a.Id == "brightness-contrast");

    private static Bgra Run(Bgra pixel, double brightness, double contrast)
    {
        var values = ((SliderValues)Adjustment.Defaults).With("brightness", brightness).With("contrast", contrast);
        var result = new Bgra[1];
        Adjustment.Prepare(values, new Histogram())([pixel], result);
        return result[0];
    }

    [Theory]
    // brightness adds percent of 255
    [InlineData(100, 20, 0, 151)]
    [InlineData(100, -20, 0, 49)]
    [InlineData(250, 20, 0, 255)]
    // contrast 50: factor 259 * 382.5 / (255 * 131.5) = 2.954 around 128
    [InlineData(150, 0, 50, 193)]
    [InlineData(100, 0, 50, 45)]
    // contrast -100: factor 259 * 0 / ... = 0, everything is mid gray
    [InlineData(10, 0, -100, 128)]
    public void Matches_hand_worked_values(byte input, double brightness, double contrast, byte expected) =>
        Assert.Equal(new Bgra(expected, expected, expected, 77), Run(new Bgra(input, input, input, 77), brightness, contrast));

    [Fact]
    public void The_defaults_change_nothing()
    {
        for (int v = 0; v < 256; v++)
        {
            var p = new Bgra((byte)v, (byte)(255 - v), (byte)(v / 2), (byte)v);
            Assert.Equal(p, Run(p, 0, 0));
        }
    }

    [Theory]
    [InlineData(1e9, 255)]
    [InlineData(-1e9, 0)]
    [InlineData(double.NaN, 100)]
    public void Values_outside_the_range_are_clamped_and_nonsense_means_the_default(double brightness, byte expected) =>
        Assert.Equal(expected, Run(new Bgra(100, 100, 100, 255), brightness, 0).R);
}
