using System.Runtime.ExceptionServices;
using Palitra.Core;
using Palitra.Tools.Adjustments;

namespace Palitra.Tools.Effects;

/// <summary>
/// The settings of one run of an effect. The app keeps them to repeat the effect: they hold
/// everything the result depends on, apart from the pixels.
/// </summary>
/// <param name="Color">The color for effects that paint with one.</param>
public sealed record EffectParameters(SliderValues Values, Bgra Color) : AdjustmentParameters;

public interface IEffect : IImageOperation
{
    /// <summary>The submenu of the Effects menu it belongs to.</summary>
    string Menu { get; }

    /// <summary>
    /// Writes the effect of <see cref="EffectRender.Area"/> into the result. Runs away from the
    /// window's thread and touches nothing else. Values arrive already within their ranges.
    /// </summary>
    void Render(EffectRender render, SliderValues values);
}

/// <summary>One run of an effect: what to read, what to write, and when to give up.</summary>
/// <param name="source">The whole layer as it was. Reading beyond its edge repeats the border pixel.</param>
/// <param name="area">The part of the layer to compute.</param>
/// <param name="result">Area sized.</param>
public sealed class EffectRender(Surface source, RectI area, Surface result, Bgra color, CancellationToken cancel)
{
    private double _progress;

    public Surface Source { get; } = source;
    public RectI Area { get; } = area;
    public Surface Result { get; } = result;
    public Bgra Color { get; } = color;
    public CancellationToken Cancel { get; } = cancel;

    /// <summary>From 0 to 1.</summary>
    public double Progress => Volatile.Read(ref _progress);

    /// <summary>
    /// Runs the body for 0 up to count on all cores but one, which stays free for the window.
    /// Stops between items once cancelled.
    /// </summary>
    /// <param name="share">How much of the whole render this loop is; the shares add up to 1.</param>
    /// <param name="local">Makes working memory, one for each thread.</param>
    public void For<T>(int count, double share, Func<T> local, Action<int, T> body)
    {
        var options = new ParallelOptions
        {
            CancellationToken = Cancel,
            MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1),
        };
        double step = share / Math.Max(1, count);
        try
        {
            Parallel.For(0, count, options, local, (i, _, memory) =>
            {
                body(i, memory);
                double seen, now = Progress;
                do
                {
                    seen = now;
                    now = Interlocked.CompareExchange(ref _progress, seen + step, seen);
                }
                while (now != seen);
                return memory;
            }, _ => { });
        }
        catch (AggregateException e)
        {
            ExceptionDispatchInfo.Throw(e.InnerExceptions[0]);
        }
    }
}
