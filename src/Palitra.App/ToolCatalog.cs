namespace Palitra.App;

public sealed record ToolInfo(string Id, string Name, char Key, string Hint);

public static class ToolCatalog
{
    // The order within one key is the order repeated presses walk through.
    public static readonly ToolInfo[] All =
    [
        new("select-rectangle", "Rectangle Select", 'S', "Drag to select. Ctrl adds, Alt subtracts, Shift keeps it square."),
        new("select-lasso", "Lasso Select", 'S', "Draw an outline. It closes when you let go."),
        new("select-ellipse", "Ellipse Select", 'S', "Drag to select. Shift keeps it round."),
        new("magic-wand", "Magic Wand", 'S', "Click to select similar colors. Shift takes the whole image."),
        new("move-pixels", "Move Selected Pixels", 'M', "Drag to move. Corners resize, right drag rotates."),
        new("move-selection", "Move Selection", 'M', "Move the outline without touching pixels."),
        new("zoom", "Zoom", 'Z', "Click to zoom in, right click to zoom out, drag to zoom to an area."),
        new("pan", "Pan", 'H', "Drag to move around the image."),
        new("fill", "Paint Bucket", 'F', "Click to fill with the primary color, right click for the secondary."),
        new("brush", "Paintbrush", 'B', "Drag to paint. The right button uses the secondary color."),
        new("eraser", "Eraser", 'E', "Drag to erase."),
        new("pencil", "Pencil", 'P', "Draw one pixel lines."),
        new("color-picker", "Color Picker", 'K', "Click to take a color. Ctrl reads all layers."),
        new("text", "Text", 'T', "Click and type. Enter starts a new line; Esc finishes."),
        new("gradient", "Gradient", 'G', "Drag from the first color to the second. Right drag swaps them."),
        new("clone-stamp", "Clone Stamp", 'L', "Ctrl+click the spot to copy from, then paint."),
        new("recolor", "Recolor", 'R', "Paint over a color to change it. The right button uses the secondary color."),
        new("line", "Line / Curve", 'O', "Drag a line, then drag its four points to bend it. , . / change caps and dash."),
        new("shapes", "Shapes", 'O', "Drag to draw a shape. A picks the next one. Right drag rotates."),
    ];

    /// <summary>The order in the Tools window and the tool list, left to right and down.</summary>
    public static readonly ToolInfo[] WindowOrder =
    [
        .. new[]
        {
            "select-rectangle", "move-pixels", "select-lasso", "move-selection", "select-ellipse", "zoom",
            "magic-wand", "pan", "fill", "gradient", "brush", "eraser", "pencil", "color-picker",
            "clone-stamp", "recolor", "text", "line", "shapes",
        }.Select(Get),
    ];

    public static ToolInfo Get(string id) => All.First(t => t.Id == id);

    /// <summary>The tool a key press selects, given the current one.</summary>
    public static string Next(char key, string current, bool backwards, Func<string, bool> available)
    {
        var group = All.Where(t => t.Key == key && available(t.Id)).Select(t => t.Id).ToList();
        if (group.Count == 0) return current;
        var at = group.IndexOf(current);
        if (at < 0) return backwards ? group[^1] : group[0];
        return group[(at + (backwards ? group.Count - 1 : 1)) % group.Count];
    }
}
