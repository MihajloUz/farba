using Palitra.Core;
using Palitra.Tools.Adjustments;
using Palitra.Tools.Effects;
using Xunit;
using static Palitra.Tools.Tests.MoveHelpers;

namespace Palitra.Tools.Tests;

public class EffectSessionTests
{
    private static readonly Bgra Gray = new(100, 100, 100, 255);
    private static readonly Bgra Blue = new(255, 0, 0, 255);
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>Fills the area with the color. A test can hold renders back or make them fail.</summary>
    private sealed class Fill : IEffect
    {
        public string Id => "fill-test";
        public string Name => "Fill test";
        public string Menu => "Tests";
        public IReadOnlyList<AdjustmentSetting> Settings { get; } =
            [new("level", "Level", 0, 100, 1, 1), new("seed", "Seed", 0, 999999, 0, 1)];
        public AdjustmentParameters Defaults => new SliderValues([new("level", 1), new("seed", 0)]);
        public bool HasDialog => true;

        /// <summary>Renders of this level wait until it is released.</summary>
        public double HeldLevel = -1;
        public readonly ManualResetEventSlim Release = new();
        /// <summary>A second level to hold, released on its own.</summary>
        public double AlsoHeld = -1;
        public readonly ManualResetEventSlim AlsoRelease = new();
        public readonly SemaphoreSlim Held = new(0);
        public bool SawCancel, Throw;
        /// <summary>Renders to the end even when cancelled.</summary>
        public bool Deaf;
        public int Busiest;
        private int _busy;

        public void Render(EffectRender render, SliderValues values)
        {
            if (values["level"] == HeldLevel)
            {
                Held.Release();
                Release.Wait();
                SawCancel = render.Cancel.IsCancellationRequested;
            }
            if (values["level"] == AlsoHeld) AlsoRelease.Wait();
            if (Throw) throw new FormatException("broken effect");
            if (Deaf)
            {
                for (int y = 0; y < render.Area.Height; y++) render.Result.Row(y).Fill(render.Color with { G = (byte)values["level"] });
                return;
            }
            // Level 0 means no change at all.
            render.For(render.Area.Height, 1, () => 0, (y, _) =>
            {
                int now = Interlocked.Increment(ref _busy);
                lock (this) Busiest = Math.Max(Busiest, now);
                var row = render.Result.Row(y);
                if (values["level"] == 0)
                    render.Source.Row(render.Area.Y + y).Slice(render.Area.X, render.Area.Width).CopyTo(row);
                else row.Fill(render.Color with { G = (byte)values["level"] });
                Thread.SpinWait(2000);
                Interlocked.Decrement(ref _busy);
            });
        }
    }

    private static Document Setup(int width = 8, int height = 4)
    {
        var d = new Document(width, height);
        for (int y = 0; y < height; y++) d.Layers[0].Surface.Row(y).Fill(Gray);
        return d;
    }

    private static Bgra[] Layer(Document d) => Snapshot(d.Layers[0].Surface);

    private static EffectParameters Level(EffectSession s, double level) =>
        s.Defaults with { Values = s.Defaults.Values.With("level", level) };

    private static Task Held(Fill effect) => effect.Held.WaitAsync(TimeSpan.FromSeconds(10), Token);

    [Fact]
    public async Task A_finished_effect_is_one_undo_step()
    {
        var d = Setup();
        var before = Layer(d);
        int entries = d.History.Entries.Count;
        var s = new EffectSession(d, new Fill(), Blue);

        await s.UpdateAsync(Level(s, 5));
        await s.FinishAsync();

        Assert.All(Layer(d), p => Assert.Equal(Blue with { G = 5 }, p));
        Assert.False(s.IsActive);
        Assert.Equal(entries + 1, d.History.Entries.Count);
        Assert.Equal("Fill test", d.History.Entries[^1].Name);
        d.History.Undo();
        Assert.Equal(before, Layer(d));
    }

    [Fact]
    public async Task Without_a_change_there_is_no_undo_step()
    {
        var d = Setup();
        int entries = d.History.Entries.Count;
        var untouched = new EffectSession(d, new Fill(), Blue);
        await untouched.FinishAsync();
        var same = new EffectSession(d, new Fill(), Blue);
        await same.UpdateAsync(Level(same, 0));
        await same.FinishAsync();

        Assert.Equal(entries, d.History.Entries.Count);
        Assert.False(d.IsDirty);
    }

    [Fact]
    public async Task Every_update_starts_from_the_original_pixels()
    {
        var d = Setup();
        var before = Layer(d);
        var s = new EffectSession(d, new Fill(), Blue);
        await s.UpdateAsync(Level(s, 9));
        await s.UpdateAsync(Level(s, 0));
        Assert.Equal(before, Layer(d));
    }

    [Fact]
    public async Task A_partial_selection_mixes_without_picking_up_hidden_colors()
    {
        var d = Setup();
        d.Layers[0].Surface[0, 0] = new Bgra(0, 0, 255, 0); // transparent, with red hidden under it
        var mask = new SelectionMask(8, 4);
        mask[0, 0] = 128;
        mask[1, 0] = 255;
        d.Select(mask, CombineMode.Replace);
        var s = new EffectSession(d, new Fill(), Blue);

        await s.UpdateAsync(Level(s, 7));

        Assert.Equal(new Bgra(255, 7, 0, 128), d.Layers[0].Surface[0, 0]);
        Assert.Equal(Blue with { G = 7 }, d.Layers[0].Surface[1, 0]);
        Assert.Equal(Gray, d.Layers[0].Surface[2, 0]);
    }

    [Fact]
    public async Task A_newer_update_replaces_one_that_is_still_rendering()
    {
        var d = Setup();
        var before = Layer(d);
        var effect = new Fill { HeldLevel = 3, AlsoHeld = 4 };
        var s = new EffectSession(d, effect, Blue);

        var first = s.UpdateAsync(Level(s, 3));
        await Held(effect);
        Assert.Equal(before, Layer(d));
        var second = s.UpdateAsync(Level(s, 4));
        effect.Release.Set();
        await first;
        Assert.Equal(before, Layer(d)); // the outdated result was never shown
        effect.AlsoRelease.Set();
        await second;

        Assert.True(effect.SawCancel);
        Assert.All(Layer(d), p => Assert.Equal(Blue with { G = 4 }, p));
    }

    [Fact]
    public async Task An_outdated_result_is_not_shown_even_if_the_effect_ignores_cancellation()
    {
        var d = Setup();
        var before = Layer(d);
        var effect = new Fill { HeldLevel = 3, AlsoHeld = 4, Deaf = true };
        var s = new EffectSession(d, effect, Blue);
        var first = s.UpdateAsync(Level(s, 3));
        await Held(effect);
        var second = s.UpdateAsync(Level(s, 4));
        effect.Release.Set();
        await first;

        Assert.Equal(before, Layer(d));
        effect.AlsoRelease.Set();
        await second;
        Assert.All(Layer(d), p => Assert.Equal(Blue with { G = 4 }, p));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_edit_ended_from_outside_cancels_the_render_and_drops_its_result(bool byNewEdit)
    {
        var d = Setup();
        var before = Layer(d);
        var effect = new Fill { HeldLevel = 3 };
        var s = new EffectSession(d, effect, Blue);
        var running = s.UpdateAsync(Level(s, 3));
        await Held(effect);

        IEditTransaction? other = null;
        if (byNewEdit) other = d.BeginEdit("Other");
        else d.History.Undo();
        Assert.False(s.IsActive);
        effect.Release.Set();
        await running;
        await s.UpdateAsync(Level(s, 5));
        await s.FinishAsync();

        Assert.True(effect.SawCancel);
        Assert.Equal(before, Layer(d));
        other?.Dispose();
    }

    [Fact]
    public async Task A_failing_effect_reaches_the_caller_and_restores_the_layer()
    {
        var d = Setup();
        var before = Layer(d);
        int entries = d.History.Entries.Count;
        var effect = new Fill();
        var s = new EffectSession(d, effect, Blue);
        await s.UpdateAsync(Level(s, 5));
        effect.Throw = true;

        await Assert.ThrowsAsync<FormatException>(() => s.UpdateAsync(Level(s, 6)));

        Assert.False(s.IsActive);
        Assert.Equal(before, Layer(d));
        Assert.Equal(entries, d.History.Entries.Count);
    }

    [Fact]
    public async Task Finish_waits_for_the_latest_render()
    {
        var d = Setup();
        var effect = new Fill { HeldLevel = 3 };
        var s = new EffectSession(d, effect, Blue);
        var running = s.UpdateAsync(Level(s, 3));
        await Held(effect);

        var finishing = s.FinishAsync();
        Assert.False(finishing.IsCompleted);
        effect.Release.Set();
        await finishing;
        await running;

        Assert.All(Layer(d), p => Assert.Equal(Blue with { G = 3 }, p));
    }

    [Fact]
    public async Task Cancel_while_finishing_restores_the_original_exactly()
    {
        var d = Setup();
        var before = Layer(d);
        int entries = d.History.Entries.Count;
        var effect = new Fill { HeldLevel = 3 };
        var s = new EffectSession(d, effect, Blue);
        await s.UpdateAsync(Level(s, 9));
        var running = s.UpdateAsync(Level(s, 3));
        await Held(effect);
        var finishing = s.FinishAsync();

        s.Cancel();
        Assert.Equal(before, Layer(d));
        effect.Release.Set();
        await finishing;
        await running;

        Assert.Equal(before, Layer(d));
        Assert.Equal(entries, d.History.Entries.Count);
    }

    [Fact]
    public void The_defaults_carry_the_color_and_a_seed_of_their_own()
    {
        var seeds = new HashSet<double>();
        for (int i = 0; i < 5; i++)
        {
            using var s = new EffectSession(Setup(), new Fill(), Blue);
            Assert.Equal(Blue, s.Defaults.Color);
            Assert.Equal(1, s.Defaults.Values["level"]);
            seeds.Add(s.Defaults.Values["seed"]);
        }
        Assert.True(seeds.Count > 1);
    }

    [Fact]
    public async Task Stored_parameters_repeat_the_result_with_their_color()
    {
        var d = Setup();
        var first = new EffectSession(d, new Fill(), Blue);
        var stored = Level(first, 500); // out of range, so clamped to 100
        await first.UpdateAsync(stored);
        await first.FinishAsync();
        var second = new EffectSession(Setup(), new Fill(), Gray);
        await second.UpdateAsync(stored);

        Assert.Equal(Blue with { G = 100 }, d.Layers[0].Surface[0, 0]);
        Assert.Equal(100, first.Parameters!.Values["level"]);
    }

    [Fact]
    public async Task Rendering_leaves_a_core_free_and_reports_progress()
    {
        var effect = new Fill();
        var s = new EffectSession(Setup(64, 2000), effect, Blue);
        Assert.Equal(0, s.Progress);

        await s.UpdateAsync(Level(s, 2));

        Assert.Equal(1, s.Progress, 6);
        Assert.InRange(effect.Busiest, 1, Math.Max(1, Environment.ProcessorCount - 1));
    }
}
