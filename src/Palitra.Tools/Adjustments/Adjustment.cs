using Palitra.Core;

namespace Palitra.Tools.Adjustments;

/// <summary>Writes the adjusted form of a row. Safe to call from several threads at once.</summary>
public delegate void RowTransform(ReadOnlySpan<Bgra> source, Span<Bgra> result);

/// <summary>What the app needs to list an adjustment or effect and to build its dialog.</summary>
public interface IImageOperation
{
    string Id { get; }
    string Name { get; }
    IReadOnlyList<AdjustmentSetting> Settings { get; }
    AdjustmentParameters Defaults { get; }
    bool HasDialog { get; }
}

public interface IAdjustment : IImageOperation
{
    /// <summary>
    /// Builds the pixel function for these parameters. Out of range values are corrected,
    /// never refused.
    /// </summary>
    RowTransform Prepare(AdjustmentParameters parameters, Histogram histogram);
}

/// <summary>An adjustment controlled by sliders, or by nothing at all.</summary>
internal sealed class SliderAdjustment(
    string id, string name, AdjustmentSetting[] settings, Func<SliderValues, Histogram, RowTransform> build)
    : IAdjustment
{
    public string Id => id;
    public string Name => name;
    public IReadOnlyList<AdjustmentSetting> Settings => settings;
    public bool HasDialog => settings.Length > 0;

    public AdjustmentParameters Defaults { get; } =
        new SliderValues(settings.Select(s => KeyValuePair.Create(s.Id, s.Default)));

    public RowTransform Prepare(AdjustmentParameters parameters, Histogram histogram) =>
        parameters is SliderValues given
            ? build(Validate(this, given), histogram)
            : throw new ArgumentException($"{name} takes slider values.", nameof(parameters));

    /// <summary>Clamps every value to its range. Missing or meaningless ones become the default.</summary>
    internal static SliderValues Validate(IImageOperation operation, SliderValues given) =>
        new(operation.Settings.Select(s => KeyValuePair.Create(
            s.Id,
            given.TryGet(s.Id, out var value) && !double.IsNaN(value)
                ? Math.Clamp(value, s.Minimum, s.Maximum)
                : s.Default)));
}
