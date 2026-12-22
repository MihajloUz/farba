namespace Palitra.Core;

public enum CombineMode { Replace, Add, Subtract, Intersect, Xor }
public enum FloodMode { Contiguous, Global }
public enum SampleSource { Layer, Image }
public enum BrushTip { Round, Square }
public enum AfterPick { Stay, PreviousTool, Pencil }
/// <summary>How tolerance compares colors: with alpha multiplied in, or as stored.</summary>
public enum ToleranceAlpha { Premultiplied, Straight }

public enum RectangleSizing { Free, FixedRatio, FixedSize }

/// <summary>
/// Pointer position in image pixels, with modifier state. Secondary is the button that started
/// the drag; BothButtons is true while the other one is held as well.
/// </summary>
public readonly record struct ToolInput(
    double X, double Y, bool Secondary, bool Ctrl, bool Shift, bool Alt, float Pressure, int ClickCount = 1,
    bool BothButtons = false);

public enum HandleKind { Scale, Move, RotationCenter }

/// <summary>A point the user can drag, in image pixels.</summary>
public readonly record struct ToolHandle(double X, double Y, HandleKind Kind);

/// <summary>What the app draws above the canvas for a tool. The outline is a closed shape in image pixels.</summary>
public sealed record ToolOverlay(
    IReadOnlyList<(double X, double Y)> Outline, IReadOnlyList<ToolHandle> Handles);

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

    /// <summary>Current outline and handles, or null for none. Read after every call to the tool.</summary>
    ToolOverlay? Overlay => null;

    /// <summary>Rotation of the live edit in degrees, clockwise, or null when there is none to show.</summary>
    double? Angle => null;
}

public sealed class ToolContext(Document document)
{
    private Bgra _primary = new(0, 0, 0, 255);
    private Bgra _secondary = new(255, 255, 255, 255);
    private double _brushSize = 2;
    private double _hardness = 0.75;
    private double _spacing = 0.15;
    private BrushTip _brushTip;
    private bool _pressureChangesSize;
    private bool _smoothPath = true;
    private bool _antialias = true;
    private BlendMode _blendMode;
    private bool _overwrite;
    private int _tolerance = 50;
    private FloodMode _floodMode;
    private SampleSource _sampleSource;
    private ToleranceAlpha _toleranceAlpha;
    private int _pickerSampleSize = 1;
    private AfterPick _afterPick;
    private CombineMode _combineMode;
    private bool _selectionAntialias = true;
    private Resampling _moveResampling = Resampling.Bilinear;
    private RectangleSizing _rectangleSizing;
    private double _rectangleWidth = 1;
    private double _rectangleHeight = 1;

    public Document Document { get; set; } = document;

    /// <summary>Image pixels per screen pixel, set by the app on zoom. Tools use it for handle hit areas.</summary>
    public double ImagePixelsPerScreenPixel { get; set; } = 1;

    /// <summary>Raised when <see cref="Primary"/> or <see cref="Secondary"/> changes.</summary>
    public event Action? ColorsChanged;

    /// <summary>Raised when any other tool setting changes.</summary>
    public event Action? SettingsChanged;

    public Bgra Primary { get => _primary; set => Set(ref _primary, value, ColorsChanged); }
    public Bgra Secondary { get => _secondary; set => Set(ref _secondary, value, ColorsChanged); }

    public double BrushSize { get => _brushSize; set => Set(ref _brushSize, value, SettingsChanged); }
    public double Hardness { get => _hardness; set => Set(ref _hardness, value, SettingsChanged); }
    /// <summary>Distance between brush stamps as a fraction of the brush size.</summary>
    public double Spacing { get => _spacing; set => Set(ref _spacing, value, SettingsChanged); }
    public BrushTip BrushTip { get => _brushTip; set => Set(ref _brushTip, value, SettingsChanged); }
    public bool PressureChangesSize { get => _pressureChangesSize; set => Set(ref _pressureChangesSize, value, SettingsChanged); }
    public bool SmoothPath { get => _smoothPath; set => Set(ref _smoothPath, value, SettingsChanged); }
    public bool Antialias { get => _antialias; set => Set(ref _antialias, value, SettingsChanged); }
    public BlendMode BlendMode { get => _blendMode; set => Set(ref _blendMode, value, SettingsChanged); }
    /// <summary>Replaces pixels, alpha included, and ignores <see cref="BlendMode"/>.</summary>
    public bool Overwrite { get => _overwrite; set => Set(ref _overwrite, value, SettingsChanged); }
    public int Tolerance { get => _tolerance; set => Set(ref _tolerance, value, SettingsChanged); }
    public FloodMode FloodMode { get => _floodMode; set => Set(ref _floodMode, value, SettingsChanged); }
    public SampleSource SampleSource { get => _sampleSource; set => Set(ref _sampleSource, value, SettingsChanged); }
    public ToleranceAlpha ToleranceAlpha { get => _toleranceAlpha; set => Set(ref _toleranceAlpha, value, SettingsChanged); }
    /// <summary>Side of the averaged square in pixels: 1, 3, 5, 11, 31 or 51.</summary>
    public int PickerSampleSize { get => _pickerSampleSize; set => Set(ref _pickerSampleSize, value, SettingsChanged); }
    /// <summary>The app switches tools; the picker only sets the color.</summary>
    public AfterPick AfterPick { get => _afterPick; set => Set(ref _afterPick, value, SettingsChanged); }
    public CombineMode CombineMode { get => _combineMode; set => Set(ref _combineMode, value, SettingsChanged); }
    public bool SelectionAntialias { get => _selectionAntialias; set => Set(ref _selectionAntialias, value, SettingsChanged); }
    public RectangleSizing RectangleSizing { get => _rectangleSizing; set => Set(ref _rectangleSizing, value, SettingsChanged); }
    /// <summary>Ratio part for FixedRatio, image pixels for FixedSize. The app keeps it above zero.</summary>
    public double RectangleWidth { get => _rectangleWidth; set => Set(ref _rectangleWidth, value, SettingsChanged); }
    /// <inheritdoc cref="RectangleWidth"/>
    public double RectangleHeight { get => _rectangleHeight; set => Set(ref _rectangleHeight, value, SettingsChanged); }

    /// <summary>How the move tools resample scaled and rotated content.</summary>
    public Resampling MoveResampling { get => _moveResampling; set => Set(ref _moveResampling, value, SettingsChanged); }

    private static void Set<T>(ref T field, T value, Action? changed)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        changed?.Invoke();
    }
}
