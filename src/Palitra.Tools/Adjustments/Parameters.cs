using System.Collections.Immutable;

namespace Palitra.Tools.Adjustments;

/// <summary>A slider the app builds a dialog from.</summary>
/// <param name="LinkGroup">Settings sharing a group can be moved together.</param>
public sealed record AdjustmentSetting(
    string Id, string Label, double Minimum, double Maximum, double Default, double Step, string? LinkGroup = null);

public abstract record AdjustmentParameters;

/// <summary>The values of an adjustment's sliders, by setting id.</summary>
public sealed record SliderValues : AdjustmentParameters
{
    private readonly ImmutableDictionary<string, double> _values;

    public SliderValues(IEnumerable<KeyValuePair<string, double>> values) => _values = values.ToImmutableDictionary();

    private SliderValues(ImmutableDictionary<string, double> values) => _values = values;

    public double this[string id] => _values[id];

    public bool TryGet(string id, out double value) => _values.TryGetValue(id, out value);

    public SliderValues With(string id, double value) => new(_values.SetItem(id, value));
}
