namespace Palitra.Core;

/// <summary>Pointer position in image pixels, with modifier state.</summary>
public readonly record struct ToolInput(
    double X, double Y, bool Secondary, bool Ctrl, bool Shift, bool Alt, float Pressure);

public interface ITool
{
    string Id { get; }
    void PointerDown(ToolInput input);
    void PointerMove(ToolInput input);
    void PointerUp(ToolInput input);
    void Cancel();
}

public sealed class ToolContext(Document document)
{
    public Document Document { get; set; } = document;
    public Bgra Primary { get; set; } = new(0, 0, 0, 255);
    public Bgra Secondary { get; set; } = new(255, 255, 255, 255);
    public double BrushSize { get; set; } = 2;
    public double Hardness { get; set; } = 0.75;
    public bool Antialias { get; set; } = true;
    public int Tolerance { get; set; } = 50;
}
