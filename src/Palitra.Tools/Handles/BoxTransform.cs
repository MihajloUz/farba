namespace Palitra.Tools.Handles;

/// <summary>
/// Where the original box is now: scaled about its middle, turned, then placed at
/// (CenterX, CenterY). A negative scale mirrors.
/// </summary>
internal readonly record struct BoxTransform(
    double CenterX, double CenterY, double ScaleX, double ScaleY, double Angle)
{
    /// <summary>Turns a vector by <see cref="Angle"/>; y grows downwards, so positive is clockwise.</summary>
    public (double X, double Y) Turn(double x, double y)
    {
        double cos = Math.Cos(Angle), sin = Math.Sin(Angle);
        return (x * cos - y * sin, x * sin + y * cos);
    }

    public (double X, double Y) Unturn(double x, double y) => (this with { Angle = -Angle }).Turn(x, y);

    /// <summary>A point given from the box's middle, in scaled but not yet turned units.</summary>
    public (double X, double Y) ToImage(double x, double y)
    {
        var (dx, dy) = Turn(x, y);
        return (CenterX + dx, CenterY + dy);
    }
}
