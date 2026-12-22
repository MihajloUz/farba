using Avalonia;
using Avalonia.Input;
using Avalonia.Styling;
using Palitra.Core;
using K = Avalonia.Input.Key;
using M = Avalonia.Input.KeyModifiers;

namespace Palitra.App;

public sealed record Command(string Id, string Title, Func<Task> Run, KeyGesture[] Keys, bool Finishes);

public sealed partial class MainWindow
{
    private readonly Dictionary<string, Command> _commands = [];

    private static KeyGesture G(K key, M modifiers = M.None) => new(key, modifiers);

    /// <param name="finishes">Whether a live tool edit is committed before the command runs.</param>
    private void Add(string id, string title, Func<Task> run, bool finishes, params KeyGesture[] keys) =>
        _commands.Add(id, new Command(id, title, run, keys, finishes));

    private void Edit(string id, string title, Func<Task> run, params KeyGesture[] keys) =>
        Add(id, title, run, true, keys);

    private void Look(string id, string title, Action run, params KeyGesture[] keys) =>
        Add(id, title, () => { run(); return Task.CompletedTask; }, false, keys);

    private void Op(string id, string title, ImageOp op, params KeyGesture[] keys) =>
        Edit(id, title, () => { _ops.Apply(ActiveDocument, op); return Task.CompletedTask; }, keys);

    private void BuildCommands()
    {
        const M C = M.Control, S = M.Shift, A = M.Alt;

        Edit("file.new", "_New…", NewImage, G(K.N, C));
        Edit("file.open", "_Open…", OpenPicked, G(K.O, C));
        Edit("file.save", "_Save", () => Save(ActiveTab), G(K.S, C));
        Edit("file.saveAs", "Save _as…", () => SaveAs(ActiveTab), G(K.S, C | S));
        Edit("file.saveAll", "Save a_ll", SaveAll, G(K.S, C | A));
        Edit("file.close", "_Close image", () => CloseTab(ActiveTab), G(K.W, C), G(K.F4, C));
        Edit("file.exit", "E_xit", () => { Close(); return Task.CompletedTask; });

        Add("edit.undo", "_Undo", () => History(ImageOp.Undo), false, G(K.Z, C));
        Add("edit.redo", "_Redo", () => History(ImageOp.Redo), false, G(K.Y, C));
        Edit("edit.cut", "Cu_t", Cut, G(K.X, C), G(K.Delete, S));
        Edit("edit.copy", "_Copy", () => Copy(false), G(K.C, C), G(K.Insert, C));
        Edit("edit.copyMerged", "Copy _merged", () => Copy(true), G(K.C, C | S));
        Edit("edit.paste", "_Paste", () => Paste(false), G(K.V, C), G(K.Insert, S));
        Edit("edit.pasteLayer", "Paste as new _layer", () => Paste(true), G(K.V, C | S));
        Edit("edit.pasteImage", "Paste as new _image", PasteAsImage, G(K.V, C | A));
        Edit("edit.erase", "_Erase selection",
            () => { _ops.Erase(ActiveDocument, default); return Task.CompletedTask; }, G(K.Delete));
        Edit("edit.fill", "_Fill selection",
            () => { _ops.Fill(ActiveDocument, Context.Primary); return Task.CompletedTask; }, G(K.Back));
        Edit("edit.fillSecondary", "Fill with secondary color",
            () => { _ops.Fill(ActiveDocument, Context.Secondary); return Task.CompletedTask; }, G(K.Back, S));
        Op("edit.invertSelection", "In_vert selection", ImageOp.InvertSelection, G(K.I, C));
        Op("edit.selectAll", "Select _all", ImageOp.SelectAll, G(K.A, C));
        Add("edit.deselect", "_Deselect", Deselect, false, G(K.D, C), G(K.Enter));
        Look("tool.finish", "Finish", () => Canvas.FinishEdit(), G(K.Escape));

        Look("view.zoomIn", "Zoom _in", () => Canvas.ZoomBy(1), G(K.OemPlus, C), G(K.Add, C));
        Look("view.zoomOut", "Zoom _out", () => Canvas.ZoomBy(-1), G(K.OemMinus, C), G(K.Subtract, C));
        Look("view.zoomWindow", "Zoom to _window", () => Canvas.ToggleFit(), G(K.B, C));
        Look("view.zoomSelection", "Zoom to _selection", ZoomToSelection, G(K.B, C | S));
        Look("view.actualSize", "_Actual size", () => Canvas.ZoomTo(1), G(K.D0, C), G(K.NumPad0, C));
        Look("view.pixelGrid", "Pixel _grid", () => { Canvas.PixelGrid = !Canvas.PixelGrid; Canvas.InvalidateVisual(); });
        Look("view.themeSystem", "Follow the system", () => SetTheme(ThemeVariant.Default));
        Look("view.themeLight", "Light", () => SetTheme(ThemeVariant.Light));
        Look("view.themeDark", "Dark", () => SetTheme(ThemeVariant.Dark));

        Op("image.crop", "_Crop to selection", ImageOp.Crop, G(K.X, C | S));
        Edit("image.resize", "_Resize…", () => AskSize("Resize", _ops.Resize), G(K.R, C));
        Edit("image.canvasSize", "Canvas _size…", () => AskSize("Canvas size", _ops.CanvasSize), G(K.R, C | S));
        Op("image.flipHorizontal", "Flip _horizontal", ImageOp.FlipHorizontal);
        Op("image.flipVertical", "Flip _vertical", ImageOp.FlipVertical);
        Op("image.rotateCw", "Rotate 90° clock_wise", ImageOp.RotateClockwise, G(K.H, C));
        Op("image.rotateCcw", "Rotate 90° cou_nterclockwise", ImageOp.RotateCounterClockwise, G(K.G, C));
        Op("image.rotate180", "Rotate _180°", ImageOp.Rotate180);
        Op("image.flatten", "_Flatten", ImageOp.Flatten, G(K.F, C | S));

        Op("layers.add", "_Add new layer", ImageOp.AddLayer, G(K.N, C | S));
        Op("layers.delete", "_Delete layer", ImageOp.DeleteLayer, G(K.Delete, C | S));
        Op("layers.duplicate", "D_uplicate layer", ImageOp.DuplicateLayer, G(K.D, C | S));
        Op("layers.merge", "_Merge layer down", ImageOp.MergeDown, G(K.M, C));
        Edit("layers.visibility", "Show or hide layer", ToggleVisibility, G(K.OemComma, C));
        Edit("layers.import", "_Import from file…", ImportLayer);
        Op("layers.flipHorizontal", "Flip layer _horizontal", ImageOp.FlipLayerHorizontal);
        Op("layers.flipVertical", "Flip layer _vertical", ImageOp.FlipLayerVertical);
        Op("layers.rotate180", "Rotate layer 180°", ImageOp.RotateLayer180);
        Edit("layers.goTop", "Go to top layer", () => GoToLayer(int.MaxValue / 2), G(K.PageUp, C | A));
        Edit("layers.goAbove", "Go to layer above", () => GoToLayer(1), G(K.PageUp, A));
        Edit("layers.goBelow", "Go to layer below", () => GoToLayer(-1), G(K.PageDown, A));
        Edit("layers.goBottom", "Go to bottom layer", () => GoToLayer(int.MinValue / 2), G(K.PageDown, C | A));
        Edit("layers.properties", "Layer _properties…", EditLayer, G(K.F4));

        (string Id, string Title, K Key)[] panels =
            [("tools", "Tools", K.F5), ("history", "History", K.F6), ("layers", "Layers", K.F7), ("colors", "Colors", K.F8)];
        foreach (var (id, title, key) in panels)
        {
            Look($"panel.{id}", title, () => _panels[id].IsVisible = !_panels[id].IsVisible, G(key));
            Look($"panel.{id}.reset", $"Reset {title} panel", () => _panels[id].Reset(), G(key, C | S));
        }

        Look("colors.swap", "Swap colors", SwapColors, G(K.X));
        Look("colors.switch", "Switch active color",
            () => { _secondaryActive = !_secondaryActive; RefreshColors(); }, G(K.C));
        Look("brush.smaller", "Narrower brush", () => Widen(-1), G(K.OemOpenBrackets));
        Look("brush.larger", "Wider brush", () => Widen(1), G(K.OemCloseBrackets));
        Look("brush.smaller5", "Narrower brush by 5", () => Widen(-5), G(K.OemOpenBrackets, C));
        Look("brush.larger5", "Wider brush by 5", () => Widen(5), G(K.OemCloseBrackets, C));
        Look("tools.list", "Tool list", () => _toolList.IsDropDownOpen = true, G(K.T, A));

        Edit("tab.next", "Next image", () => SwitchBy(1), G(K.Tab, C), G(K.PageDown, C));
        Edit("tab.previous", "Previous image", () => SwitchBy(-1), G(K.Tab, C | S), G(K.PageUp, C));
        Edit("tab.moveLeft", "Move tab left", () => MoveTab(-1), G(K.PageUp, C | S));
        Edit("tab.moveRight", "Move tab right", () => MoveTab(1), G(K.PageDown, C | S));
        for (var n = 1; n <= 9; n++)
        {
            var index = n - 1;
            Edit($"tab.goto{n}", $"Image {n}", () => { if (index < _tabs.Count) Show(_tabs[index]); return Task.CompletedTask; },
                G(K.D0 + n, C), G(K.D0 + n, A));
        }

        double Page(double length) => length * .9;
        Look("scroll.up", "Scroll up", () => Canvas.Scroll(0, Page(Canvas.Bounds.Height)), G(K.PageUp));
        Look("scroll.down", "Scroll down", () => Canvas.Scroll(0, -Page(Canvas.Bounds.Height)), G(K.PageDown));
        Look("scroll.left", "Scroll left", () => Canvas.Scroll(Page(Canvas.Bounds.Width), 0), G(K.PageUp, S), G(K.Home));
        Look("scroll.right", "Scroll right", () => Canvas.Scroll(-Page(Canvas.Bounds.Width), 0), G(K.PageDown, S), G(K.End));
        Look("scroll.topLeft", "Show top left", () => Canvas.ShowImagePoint(default, default), G(K.Home, S));
        Look("scroll.bottomRight", "Show bottom right", () => Canvas.ShowImagePoint(Far,
            new Point(Canvas.Bounds.Width, Canvas.Bounds.Height)), G(K.End, S));
        Look("scroll.centerTopLeft", "Center top left corner", () => Canvas.ShowImagePoint(default, Middle), G(K.Home, C));
        Look("scroll.centerBottomRight", "Center bottom right corner", () => Canvas.ShowImagePoint(Far, Middle), G(K.End, C));

        Edit("help.about", "_About", () => _dialogs.ShowError($"{AppInfo.Name}: an open-source image editor."));
    }

    private Point Far => new(ActiveDocument.Width, ActiveDocument.Height);
    private Point Middle => new(Canvas.Bounds.Width / 2, Canvas.Bounds.Height / 2);

    private static void SetTheme(ThemeVariant variant) => Application.Current!.RequestedThemeVariant = variant;

    private void Widen(int by)
    {
        Context.BrushSize = Math.Clamp(Context.BrushSize + by, 1, 2000);
        RefreshOptions();
    }

    private Task History(ImageOp op)
    {
        // Undo during a stroke or live edit only drops that edit.
        if (!Canvas.CancelEdit()) _ops.Apply(ActiveDocument, op);
        return Task.CompletedTask;
    }

    private Task Deselect()
    {
        if (Canvas.Tool?.HasLiveEdit == true) Canvas.FinishEdit();
        else _ops.Apply(ActiveDocument, ImageOp.Deselect);
        return Task.CompletedTask;
    }

    private void ZoomToSelection()
    {
        var b = ActiveDocument.Selection.Bounds;
        Canvas.ZoomToRect(new Rect(b.X, b.Y, b.Width, b.Height));
    }
}
