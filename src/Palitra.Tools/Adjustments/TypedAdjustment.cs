using Palitra.Core;

namespace Palitra.Tools.Adjustments;

/// <summary>An adjustment with its own editor in the app instead of sliders.</summary>
internal sealed class TypedAdjustment<T>(string id, string name, T defaults, Func<T, RowTransform> build) : IAdjustment
    where T : AdjustmentParameters
{
    public string Id => id;
    public string Name => name;
    public IReadOnlyList<AdjustmentSetting> Settings => [];
    public AdjustmentParameters Defaults => defaults;
    public bool HasDialog => true;

    public RowTransform Prepare(AdjustmentParameters parameters, Histogram histogram) =>
        parameters is T typed
            ? build(typed)
            : throw new ArgumentException($"{name} takes {typeof(T).Name}.", nameof(parameters));
}
