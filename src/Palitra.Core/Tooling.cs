namespace Palitra.Core;

public enum CombineMode { Replace, Add, Subtract, Intersect, Xor }
public enum FloodMode { Contiguous, Global }
public enum SampleSource { Layer, Image }

/// <summary>Pointer position in image pixels, with modifier state.</summary>
public readonly record struct ToolInput(
    double X, double Y, bool Secondary, bool Ctrl, bool Shift, bool Alt, float Pressure, int ClickCount = 1);

public interface ITool
{
    string Id { get; }
    void PointerDown(ToolInput input);
    void PointerMove(ToolInput input);
    void PointerUp(ToolInput input);

    /// <summary>Drops the unfinished edit and restores the pixels.</summary>
    void Cancel();

    /// <summary>True while an edit can still be adjusted after the pointer is released.</summary>
    bool HasLiveEdit => false;

    /// <summary>Commits the live edit. Does nothing without one.</summary>
    void Finish() { }

    /// <summary>Moves the live edit by whole pixels. Returns false if there is nothing to move.</summary>
    bool Nudge(int dx, int dy) => false;
}

public sealed class ToolContext(Document document)
{
    private Bgra _primary = new(0, 0, 0, 255);
    private Bgra _secondary = new(255, 255, 255, 255);

    public Document Document { get; set; } = document;

    public Bgra Primary
    {
        get => _primary;
        set { if (_primary != value) { _primary = value; ColorsChanged?.Invoke(); } }
    }

    public Bgra Secondary
    {
        get => _secondary;
        set { if (_secondary != value) { _secondary = value; ColorsChanged?.Invoke(); } }
    }

    public event Action? ColorsChanged;

    public double BrushSize { get; set; } = 2;
    public double Hardness { get; set; } = 0.75;
    /// <summary>Distance between brush stamps as a fraction of the brush size.</summary>
    public double Spacing { get; set; } = 0.15;
    public bool Antialias { get; set; } = true;
    public BlendMode BlendMode { get; set; }
    /// <summary>Replaces pixels, alpha included, and ignores <see cref="BlendMode"/>.</summary>
    public bool Overwrite { get; set; }

    public int Tolerance { get; set; } = 50;
    public FloodMode FloodMode { get; set; }
    public SampleSource SampleSource { get; set; }

    public CombineMode CombineMode { get; set; }
    public bool SelectionAntialias { get; set; } = true;
}
