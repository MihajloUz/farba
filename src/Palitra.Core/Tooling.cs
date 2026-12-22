namespace Palitra.Core;

public enum CombineMode { Replace, Add, Subtract, Intersect, Xor }
public enum FloodMode { Contiguous, Global }
public enum SampleSource { Layer, Image }
public enum BrushTip { Round, Square }
public enum AfterPick { Stay, PreviousTool, Pencil }
/// <summary>How tolerance compares colors: with alpha multiplied in, or as stored.</summary>
public enum ToleranceAlpha { Premultiplied, Straight }

public enum RectangleSizing { Free, FixedRatio, FixedSize }

/// <summary>The preset shapes of the shapes tool.</summary>
public enum ShapeKind
{
    Rectangle, RoundedRectangle, Ellipse, Triangle, RightTriangle, Diamond, Parallelogram, Trapezoid,
    Pentagon, Hexagon, Octagon, FourPointStar, FivePointStar, SixPointStar,
    ArrowLeft, ArrowRight, ArrowUp, ArrowDown, DoubleArrow,
    BoxBubble, RoundBubble, ThoughtCloud, Heart, Plus,
}
public enum ShapeStyle { Outline, Filled, Both }
public enum LineDash { Solid, Dash, Dot, DashDot, DashDotDot }
public enum CurveType { Spline, Bezier }
public enum LineCap { Flat, Round, Arrow, FilledArrow }
public enum TextAlign { Left, Center, Right }
public enum GradientShape { Linear, Reflected, Diamond, Radial, Conical, Spiral, SpiralReverse }
public enum GradientRepeat { None, Wrap, Mirror }
/// <summary>A gradient paints colors, or only changes alpha.</summary>
public enum GradientChannel { Color, Transparency }
/// <summary>What the recolor tool replaces: the first color clicked, or the other color slot.</summary>
public enum RecolorSampling { FirstClick, SecondaryColor }
/// <summary>Keys the app passes to a text tool while it is editing.</summary>
public enum TextKey { Left, Right, Up, Down, Home, End, Backspace, Delete, Enter, SelectAll }

/// <summary>
/// Pointer position in image pixels, with modifier state. Secondary is the button that started
/// the drag; BothButtons is true while the other one is held as well.
/// </summary>
public readonly record struct ToolInput(
    double X, double Y, bool Secondary, bool Ctrl, bool Shift, bool Alt, float Pressure, int ClickCount = 1,
    bool BothButtons = false);

public enum HandleKind
{
    Scale, Move, RotationCenter,
    /// <summary>A free point: a curve point or a gradient end.</summary>
    Point,
    /// <summary>Where the clone stamp reads from.</summary>
    CloneSource,
}

/// <summary>A point the user can drag, in image pixels.</summary>
public readonly record struct ToolHandle(double X, double Y, HandleKind Kind);

/// <summary>What the app draws above the canvas for a tool. The outline is a closed shape in image pixels.</summary>
public sealed record ToolOverlay(
    IReadOnlyList<(double X, double Y)> Outline, IReadOnlyList<ToolHandle> Handles)
{
    /// <summary>True when the outline is a path that must not be closed.</summary>
    public bool OpenOutline { get; init; }

    /// <summary>The text caret as a segment in image pixels, or null for none.</summary>
    public ((double X, double Y) Top, (double X, double Y) Bottom)? Caret { get; init; }

    /// <summary>Selected text, to be tinted.</summary>
    public IReadOnlyList<OverlayRect> Highlights { get; init; } = [];
}

/// <summary>An axis-aligned rectangle in image pixels.</summary>
public readonly record struct OverlayRect(double X, double Y, double Width, double Height);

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

/// <summary>
/// A tool that takes typed text. While <see cref="IsEditing"/> the app sends it text and keys
/// instead of running single-key shortcuts.
/// </summary>
public interface ITextTool : ITool
{
    bool IsEditing { get; }

    /// <summary>The selected part of the text, empty without a selection. For copy and cut.</summary>
    string SelectedText { get; }

    /// <summary>Inserts typed or pasted text over the selection.</summary>
    void TypeText(string text);

    /// <summary>Ctrl moves by word; Shift extends the selection. False if the key did nothing.</summary>
    bool KeyPress(TextKey key, bool ctrl, bool shift);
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

    private ShapeKind _shapeKind;
    private ShapeStyle _shapeStyle;
    private double _cornerRadius = 10;
    private LineDash _lineDash;
    private CurveType _curveType;
    private LineCap _startCap;
    private LineCap _endCap;
    private string _fontFamily = "";
    private double _fontSize = 24;
    private bool _bold;
    private bool _italic;
    private bool _underline;
    private bool _strikeout;
    private TextAlign _textAlign;
    private GradientShape _gradientShape;
    private GradientRepeat _gradientRepeat;
    private GradientChannel _gradientChannel;
    private RecolorSampling _recolorSampling;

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

    public ShapeKind ShapeKind { get => _shapeKind; set => Set(ref _shapeKind, value, SettingsChanged); }
    public ShapeStyle ShapeStyle { get => _shapeStyle; set => Set(ref _shapeStyle, value, SettingsChanged); }
    /// <summary>Corner radius of the rounded rectangle, in image pixels.</summary>
    public double CornerRadius { get => _cornerRadius; set => Set(ref _cornerRadius, value, SettingsChanged); }
    /// <summary>Dash pattern of lines and shape outlines. Their width is <see cref="BrushSize"/>.</summary>
    public LineDash LineDash { get => _lineDash; set => Set(ref _lineDash, value, SettingsChanged); }
    public CurveType CurveType { get => _curveType; set => Set(ref _curveType, value, SettingsChanged); }
    public LineCap StartCap { get => _startCap; set => Set(ref _startCap, value, SettingsChanged); }
    public LineCap EndCap { get => _endCap; set => Set(ref _endCap, value, SettingsChanged); }
    /// <summary>Empty, or a family that is not installed, means the system default font.</summary>
    public string FontFamily { get => _fontFamily; set => Set(ref _fontFamily, value, SettingsChanged); }
    /// <summary>Text height in image pixels.</summary>
    public double FontSize { get => _fontSize; set => Set(ref _fontSize, value, SettingsChanged); }
    public bool Bold { get => _bold; set => Set(ref _bold, value, SettingsChanged); }
    public bool Italic { get => _italic; set => Set(ref _italic, value, SettingsChanged); }
    public bool Underline { get => _underline; set => Set(ref _underline, value, SettingsChanged); }
    public bool Strikeout { get => _strikeout; set => Set(ref _strikeout, value, SettingsChanged); }
    public TextAlign TextAlign { get => _textAlign; set => Set(ref _textAlign, value, SettingsChanged); }
    public GradientShape GradientShape { get => _gradientShape; set => Set(ref _gradientShape, value, SettingsChanged); }
    public GradientRepeat GradientRepeat { get => _gradientRepeat; set => Set(ref _gradientRepeat, value, SettingsChanged); }
    public GradientChannel GradientChannel { get => _gradientChannel; set => Set(ref _gradientChannel, value, SettingsChanged); }
    public RecolorSampling RecolorSampling { get => _recolorSampling; set => Set(ref _recolorSampling, value, SettingsChanged); }
    /// <summary>How the move tools resample scaled and rotated content.</summary>
    public Resampling MoveResampling { get => _moveResampling; set => Set(ref _moveResampling, value, SettingsChanged); }

    private static void Set<T>(ref T field, T value, Action? changed)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        changed?.Invoke();
    }
}
