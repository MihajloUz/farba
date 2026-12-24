using Palitra.Core;
using Palitra.Tools.Adjustments;
using Palitra.Tools.Moving;

namespace Palitra.Tools.Effects;

/// <summary>
/// A live preview of an effect on the active layer. Effects render in the background into a
/// buffer of their own; only the caller's thread writes to the document, after an await.
/// If the document ends the edit, for example by undo, the session becomes inactive.
/// </summary>
public sealed class EffectSession : IDisposable
{
    private readonly Document _document;
    private readonly IEffect _effect;
    private readonly IEditTransaction _edit;
    private readonly RectI _area;
    private readonly SelectionSnapshot _selection;
    private readonly bool _solid;
    private readonly Surface _original;
    private Surface? _result;
    private Task _latest = Task.CompletedTask;
    private CancellationTokenSource? _cancel;
    private EffectRender? _render;
    private bool _closed;

    public EffectSession(Document document, IEffect effect, Bgra color)
    {
        (_document, _effect) = (document, effect);
        _edit = document.BeginEdit(effect.Name);
        _area = document.Selection.IsEmpty
            ? new RectI(0, 0, document.Width, document.Height)
            : document.Selection.Bounds;
        _selection = new SelectionSnapshot(document.Selection, _area);
        _solid = _selection.IsSolid;
        _original = _edit.Target.Clone();

        var values = (SliderValues)effect.Defaults;
        if (effect.Settings.FirstOrDefault(s => s.Id == "seed") is { } seed)
            values = values.With(seed.Id, Random.Shared.Next((int)seed.Minimum, (int)seed.Maximum + 1));
        Defaults = new EffectParameters(values, color);

        document.History.Changed += OnHistoryChanged;
    }

    /// <summary>What the dialog starts with.</summary>
    public EffectParameters Defaults { get; }

    /// <summary>What was last asked for, within range; null before the first update.</summary>
    public EffectParameters? Parameters { get; private set; }

    /// <summary>How far the latest render is, from 0 to 1.</summary>
    public double Progress => _render?.Progress ?? 0;

    public bool IsActive
    {
        get
        {
            if (_closed) return false;
            try
            {
                _ = _edit.Target;
                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }
    }

    /// <summary>
    /// Renders these settings from the original pixels, giving up on any render still running.
    /// The layer keeps the previous preview until the new one is ready. An error from the effect
    /// restores the layer, ends the session and is thrown here.
    /// </summary>
    public Task UpdateAsync(EffectParameters parameters)
    {
        if (!IsActive) return Task.CompletedTask;
        Parameters = parameters with { Values = SliderAdjustment.Validate(_effect, parameters.Values) };
        _cancel?.Cancel();
        _cancel = new CancellationTokenSource();
        return _latest = Run(_latest, Parameters, _cancel);
    }

    private async Task Run(Task previous, EffectParameters parameters, CancellationTokenSource cancel)
    {
        // One render at a time, so that they can share the result buffer. An earlier failure
        // belongs to whoever awaited it.
        await previous.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext
            | ConfigureAwaitOptions.SuppressThrowing);
        if (cancel.IsCancellationRequested) return;

        var result = _result ??= new Surface(_area.Width, _area.Height);
        var render = _render = new EffectRender(_original, _area, result, parameters.Color, cancel.Token);
        try
        {
            await Task.Run(() => _effect.Render(render, parameters.Values), cancel.Token);
        }
        catch when (cancel.IsCancellationRequested)
        {
            return; // nobody wants this result any more, whatever happened to it
        }
        catch
        {
            Cancel();
            throw;
        }
        if (!cancel.IsCancellationRequested && IsActive) Show(result);
    }

    /// <summary>Waits for the latest render, then keeps it as one undo step, or none without a change.</summary>
    public async Task FinishAsync()
    {
        Task waited;
        do await (waited = _latest);
        while (waited != _latest);
        if (!IsActive) return;

        if (Changed()) Close(_edit.Commit);
        else Close(_edit.Dispose);
    }

    /// <summary>Restores the original pixels at once, without waiting for a render to stop.</summary>
    public void Cancel() => Close(_edit.Dispose);

    public void Dispose() => Cancel();

    private void Close(Action end)
    {
        if (_closed) return;
        _closed = true;
        _document.History.Changed -= OnHistoryChanged;
        _cancel?.Cancel();
        end();
    }

    private void OnHistoryChanged()
    {
        // Ended from outside.
        if (!IsActive) Close(() => { });
    }

    private void Show(Surface result)
    {
        _edit.Touch(_area);
        var target = _edit.Target;
        for (int y = 0; y < _area.Height; y++)
        {
            var row = target.Row(_area.Y + y).Slice(_area.X, _area.Width);
            if (_solid) result.Row(y).CopyTo(row);
            else
            {
                var source = _original.Row(_area.Y + y).Slice(_area.X, _area.Width);
                for (int x = 0; x < row.Length; x++)
                    row[x] = Mix(source[x], result[x, y], _selection[x, y]);
            }
        }
    }

    /// <summary>Mixes with alpha multiplied in, so that a transparent pixel adds no color.</summary>
    private static Bgra Mix(Bgra from, Bgra to, int amount)
    {
        if (amount == 0 || from == to) return from;
        if (amount == 255) return to;
        int fromShare = from.A * (255 - amount), toShare = to.A * amount, total = fromShare + toShare;
        if (total == 0) return from;
        byte Channel(byte a, byte b) => (byte)((a * fromShare + b * toShare + total / 2) / total);
        return new Bgra(
            Channel(from.B, to.B), Channel(from.G, to.G), Channel(from.R, to.R), (byte)((total + 127) / 255));
    }

    private bool Changed()
    {
        var target = _edit.Target;
        for (int y = _area.Y; y < _area.Y + _area.Height; y++)
            if (!target.Row(y).Slice(_area.X, _area.Width)
                    .SequenceEqual(_original.Row(y).Slice(_area.X, _area.Width)))
                return true;
        return false;
    }
}
