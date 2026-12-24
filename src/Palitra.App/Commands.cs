using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Palitra.Core;
using K = Avalonia.Input.Key;
using M = Avalonia.Input.KeyModifiers;

namespace Palitra.App;

public sealed record Command(string Id, string Title, Func<Task> Run, KeyGesture[] Keys);

public sealed partial class MainWindow
{
    private readonly Dictionary<string, Command> _commands = [];

    // Kept inside the app: the system clipboard has no format for a selection outline.
    private SelectionMask? _copiedSelection;

    private void CopySelection()
    {
        var selection = ActiveDocument.Selection;
        if (selection.IsEmpty) return;
        var mask = new SelectionMask(ActiveDocument.Width, ActiveDocument.Height);
        for (var y = 0; y < mask.Height; y++)
            for (var x = 0; x < mask.Width; x++) mask[x, y] = selection.Coverage(x, y);
        _copiedSelection = mask;
    }

    private void PasteSelection(Document document, CombineMode mode)
    {
        if (_copiedSelection is not { } copied) return;
        var mask = new SelectionMask(document.Width, document.Height);
        for (var y = 0; y < Math.Min(mask.Height, copied.Height); y++)
            for (var x = 0; x < Math.Min(mask.Width, copied.Width); x++) mask[x, y] = copied[x, y];
        document.Select(mask, mode);
    }

    /// <summary>
    /// These change neither the document nor the selection, so a live edit stays adjustable:
    /// X recolors a live fill. Anything not listed commits the edit first.
    /// </summary>
    private static readonly HashSet<string> LeavesEditOpen =
    [
        "edit.copySelection",
        "colors.swap", "colors.switch", "brush.smaller", "brush.larger", "brush.smaller5", "brush.larger5",
        "view.zoomIn", "view.zoomOut", "view.zoomWindow", "view.zoomSelection", "view.actualSize", "view.pixelGrid",
        "view.rulers", "view.pixels", "view.inches", "view.centimeters",
        "view.themeSystem", "view.themeLight", "view.themeDark",
        "scroll.home", "scroll.end", "scroll.up", "scroll.down", "scroll.left", "scroll.right", "scroll.topLeft", "scroll.bottomRight",
        "scroll.centerTopLeft", "scroll.centerBottomRight",
        "panel.tools", "panel.history", "panel.layers", "panel.colors",
        "panel.tools.reset", "panel.history.reset", "panel.layers.reset", "panel.colors.reset",
        "tools.list", "tab.menu", "help.shortcuts", "help.about", "help.menu",
        "shape.next", "shape.previous", "line.startCap", "line.dash", "line.endCap",
    ];

    private static KeyGesture G(K key, M modifiers = M.None) => new(key, modifiers);

    private void Edit(string id, string title, Func<Task> run, params KeyGesture[] keys) =>
        _commands.Add(id, new Command(id, title, run, keys));

    private void Look(string id, string title, Action run, params KeyGesture[] keys) =>
        Edit(id, title, () => { run(); return Task.CompletedTask; }, keys);

    private void Op(string id, string title, Action<Document> change, params KeyGesture[] keys) =>
        Edit(id, title, () => { change(ActiveDocument); return Task.CompletedTask; }, keys);

    /// <summary>For changes that can take most of a second on a large image.</summary>
    private void Slow(string id, string title, Action<Document> change, params KeyGesture[] keys) =>
        Edit(id, title, () => Busy(() => change(ActiveDocument)), keys);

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

        BuildOperationCommands();

        Edit("edit.undo", "_Undo", () => History(undo: true), G(K.Z, C));
        Edit("edit.redo", "_Redo", () => History(undo: false), G(K.Y, C));
        Edit("edit.cut", "Cu_t", Cut, G(K.X, C), G(K.Delete, S));
        Edit("edit.copy", "_Copy", () => Copy(false), G(K.C, C), G(K.Insert, C));
        Edit("edit.copyMerged", "Copy _merged", () => Copy(true), G(K.C, C | S));
        Edit("edit.paste", "_Paste", () => Paste(false), G(K.V, C), G(K.Insert, S));
        Edit("edit.pasteLayer", "Paste as new _layer", () => Paste(true), G(K.V, C | S));
        Edit("edit.pasteImage", "Paste as new _image", PasteAsImage, G(K.V, C | A));
        Look("edit.copySelection", "Copy selection outline", CopySelection, G(K.C, C | A | S));
        foreach (var mode in Enum.GetValues<CombineMode>())
        {
            var id = "edit.pasteSelection" + (mode == CombineMode.Replace ? "" : "." + mode.ToString().ToLowerInvariant());
            KeyGesture[] keys = mode == CombineMode.Replace ? [G(K.V, C | A | S)] : [];
            Op(id, mode.ToString(), d => PasteSelection(d, mode), keys);
        }
        Op("edit.erase", "_Erase selection", d => d.EraseSelection(default), G(K.Delete));
        Op("edit.fill", "_Fill selection", d => d.FillSelection(Context.Primary), G(K.Back));
        Op("edit.fillSecondary", "Fill with secondary color", d => d.FillSelection(Context.Secondary), G(K.Back, S));
        Op("edit.invertSelection", "In_vert selection", d => d.InvertSelection(), G(K.I, C));
        Op("edit.selectAll", "Select _all", d => d.SelectAll(), G(K.A, C));
        Edit("edit.deselect", "_Deselect", Deselect, G(K.D, C), G(K.Enter));
        Look("tool.finish", "Finish", () => Canvas.FinishEdit(), G(K.Escape));

        Look("view.zoomIn", "Zoom _in", () => Canvas.ZoomBy(1), G(K.OemPlus, C), G(K.Add, C));
        Look("view.zoomOut", "Zoom _out", () => Canvas.ZoomBy(-1), G(K.OemMinus, C), G(K.Subtract, C));
        Look("view.zoomWindow", "Zoom to _window", () => Canvas.ToggleFit(), G(K.B, C));
        Look("view.zoomSelection", "Zoom to _selection", ZoomToSelection, G(K.B, C | S));
        Look("view.actualSize", "_Actual size", () => Canvas.ZoomTo(1), G(K.D0, C), G(K.NumPad0, C));
        Look("view.pixelGrid", "Pixel _grid", () => { Canvas.PixelGrid = !Canvas.PixelGrid; Canvas.InvalidateVisual(); });
        Look("view.rulers", "_Rulers", () => RulersShown = !RulersShown);
        Look("view.pixels", "_Pixels", () => Unit = Unit.Pixels);
        Look("view.inches", "_Inches", () => Unit = Unit.Inches);
        Look("view.centimeters", "_Centimeters", () => Unit = Unit.Centimeters);
        Look("view.themeSystem", "Follow the system", () => SetTheme(ThemeVariant.Default));
        Look("view.themeLight", "Light", () => SetTheme(ThemeVariant.Light));
        Look("view.themeDark", "Dark", () => SetTheme(ThemeVariant.Dark));

        Slow("image.crop", "_Crop to selection", d => d.CropToSelection(), G(K.X, C | S));
        Edit("image.resize", "_Resize…", ResizeImage, G(K.R, C));
        Edit("image.canvasSize", "Canvas _size…", ResizeCanvas, G(K.R, C | S));
        Slow("image.flipHorizontal", "Flip _horizontal", d => d.Flip(FlipAxis.Horizontal));
        Slow("image.flipVertical", "Flip _vertical", d => d.Flip(FlipAxis.Vertical));
        Slow("image.rotateCw", "Rotate 90° clock_wise", d => d.Rotate(Rotation.Clockwise90), G(K.H, C));
        Slow("image.rotateCcw", "Rotate 90° cou_nterclockwise", d => d.Rotate(Rotation.CounterClockwise90), G(K.G, C));
        Slow("image.rotate180", "Rotate _180°", d => d.Rotate(Rotation.Half));
        Slow("image.flatten", "_Flatten", d => d.Flatten(), G(K.F, C | S));

        Op("layers.add", "_Add new layer", d => d.AddLayer(), G(K.N, C | S));
        Edit("layers.delete", "_Delete layer", DeleteLayer, G(K.Delete, C | S));
        Op("layers.duplicate", "D_uplicate layer", d => d.DuplicateLayer(d.ActiveLayerIndex), G(K.D, C | S));
        Edit("layers.merge", "_Merge layer down", MergeDown, G(K.M, C));
        Edit("layers.visibility", "Show or hide layer", ToggleVisibility, G(K.OemComma, C));
        Edit("layers.import", "_Import from file…", ImportLayer);
        Op("layers.flipHorizontal", "Flip layer _horizontal",
            d => d.FlipLayer(d.ActiveLayerIndex, FlipAxis.Horizontal));
        Op("layers.flipVertical", "Flip layer _vertical", d => d.FlipLayer(d.ActiveLayerIndex, FlipAxis.Vertical));
        Op("layers.rotate180", "Rotate layer 180°", d =>
        {
            // A half turn is both flips. The document has no single call for one layer.
            d.FlipLayer(d.ActiveLayerIndex, FlipAxis.Horizontal);
            d.FlipLayer(d.ActiveLayerIndex, FlipAxis.Vertical);
        });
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
            () => _colors?.SwitchActive(), G(K.C));
        Look("brush.smaller", "Narrower brush", () => Widen(-1), G(K.OemOpenBrackets));
        Look("brush.larger", "Wider brush", () => Widen(1), G(K.OemCloseBrackets));
        Look("brush.smaller5", "Narrower brush by 5", () => Widen(-5), G(K.OemOpenBrackets, C));
        Look("brush.larger5", "Wider brush by 5", () => Widen(5), G(K.OemCloseBrackets, C));
        Look("shape.next", "Next shape", () => StepShape(1), G(K.A));
        Look("shape.previous", "Previous shape", () => StepShape(-1), G(K.A, S));
        Look("line.startCap", "Next start cap", () => StepLine("line", () => Context.StartCap = After(Context.StartCap)), G(K.OemComma));
        Look("line.dash", "Next dash style", () =>
            StepLine(ToolId == "shapes" ? "shapes" : "line", () => Context.LineDash = After(Context.LineDash)), G(K.OemPeriod));
        Look("line.endCap", "Next end cap", () => StepLine("line", () => Context.EndCap = After(Context.EndCap)), G(K.OemQuestion));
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
        Look("scroll.left", "Scroll left", () => Canvas.Scroll(Page(Canvas.Bounds.Width), 0), G(K.PageUp, S));
        // Home and End scroll sideways; pressed twice in a row they go to the corner.
        Look("scroll.home", "Scroll left, twice for the top left", () => HomeOrEnd(K.Home, "scroll.left", "scroll.topLeft"), G(K.Home));
        Look("scroll.right", "Scroll right", () => Canvas.Scroll(-Page(Canvas.Bounds.Width), 0), G(K.PageDown, S));
        Look("scroll.end", "Scroll right, twice for the bottom right", () => HomeOrEnd(K.End, "scroll.right", "scroll.bottomRight"), G(K.End));
        Look("scroll.topLeft", "Show top left", () => Canvas.ShowImagePoint(default, default), G(K.Home, S));
        Look("scroll.bottomRight", "Show bottom right", () => Canvas.ShowImagePoint(Far,
            new Point(Canvas.Bounds.Width, Canvas.Bounds.Height)), G(K.End, S));
        Look("scroll.centerTopLeft", "Center top left corner", () => Canvas.ShowImagePoint(default, Middle), G(K.Home, C));
        Look("scroll.centerBottomRight", "Center bottom right corner", () => Canvas.ShowImagePoint(Far, Middle), G(K.End, C));

        Edit("tab.menu", "Image tab menu", () =>
        {
            // Posted: running a command rebuilds the tab strip, which would close the menu.
            Dispatcher.UIThread.Post(() =>
            {
                var card = _tabStrip.Children[_tabs.IndexOf(ActiveTab)];
                card.ContextMenu!.Open(card);
            });
            return Task.CompletedTask;
        }, G(K.OemMinus, A), G(K.Subtract, A));
        Edit("help.shortcuts", "_Keyboard shortcuts", () => _dialogs.ShowShortcuts(Shortcuts()));
        Look("help.menu", "Help menu", () => HelpButton.Flyout!.ShowAt(HelpButton), G(K.H, A));
        Edit("help.about", "_About", () => _dialogs.ShowError($"{AppInfo.Name} {AppInfo.Version}: an open-source image editor."));
    }

    private (Key Key, long At) _lastHomeOrEnd;

    private void HomeOrEnd(Key key, string once, string twice)
    {
        var now = Environment.TickCount64;
        var again = _lastHomeOrEnd.Key == key && now - _lastHomeOrEnd.At < 500;
        _lastHomeOrEnd = (key, again ? 0 : now);
        _commands[again ? twice : once].Run();
    }

    private IReadOnlyList<(string What, string Keys)> Shortcuts()
    {
        static string Name(KeyGesture g)
        {
            var key = g.Key switch
            {
                >= K.D0 and <= K.D9 => (g.Key - K.D0).ToString(),
                >= K.NumPad0 and <= K.NumPad9 => $"Numpad {g.Key - K.NumPad0}",
                K.Add => "Numpad Plus",
                K.Subtract => "Numpad Minus",
                K.OemPlus => "Plus",
                K.OemMinus => "Minus",
                K.OemOpenBrackets => "[",
                K.OemCloseBrackets => "]",
                K.OemPipe => "\\",
                K.OemQuestion => "/",
                K.OemPeriod => ".",
                K.OemComma => ",",
                K.Back => "Backspace",
                K.Return => "Enter",
                _ => g.Key.ToString(),
            };
            var held = new[] { (M.Control, "Ctrl+"), (M.Shift, "Shift+"), (M.Alt, "Alt+") }
                .Where(h => g.KeyModifiers.HasFlag(h.Item1)).Select(h => h.Item2);
            return string.Concat(held) + key;
        }
        var tools = ToolCatalog.All.Select(t => (t.Name, t.Key.ToString()));
        var commands = _commands.Values.Where(c => c.Keys.Length > 0)
            // In its menu this one is called "Replace", which says nothing on its own.
            .Select(c => (c.Id == "edit.pasteSelection" ? "Paste selection outline" : c.Title.Replace("_", "").TrimEnd('…'), string.Join(", ", c.Keys.Select(Name).Distinct())));
        // These are read straight from the keyboard and mouse, not through commands.
        (string, string)[] held =
        [
            ("Move by one pixel", "Arrows"), ("Move by ten pixels", "Ctrl+Arrows"),
            ("Pan with any tool", "Space+drag, middle drag"), ("Zoom at the mouse", "Ctrl+wheel"),
        ];
        return [.. tools, .. commands, .. held];
    }

    private Point Far => new(ActiveDocument.Width, ActiveDocument.Height);
    private Point Middle => new(Canvas.Bounds.Width / 2, Canvas.Bounds.Height / 2);

    private void SetTheme(ThemeVariant variant)
    {
        Application.Current!.RequestedThemeVariant = variant;
        Recent.Theme = variant == ThemeVariant.Default ? null : variant.ToString();
    }

    private void Widen(int by)
    {
        Context.BrushSize = Math.Clamp(Context.BrushSize + by, 1, 2000);
        RefreshOptions();
    }

    private static T After<T>(T value, int by = 1) where T : struct, Enum
    {
        var all = Enum.GetValues<T>();
        return all[(Array.IndexOf(all, value) + by + all.Length) % all.Length];
    }

    private void StepShape(int by)
    {
        if (ToolId != "shapes") return;
        Context.ShapeKind = After(Context.ShapeKind, by);
        RefreshOptions();
    }

    /// <summary>The keys of one tool do nothing while another is active.</summary>
    private void StepLine(string tool, Action change)
    {
        if (ToolId != tool) return;
        change();
        RefreshOptions();
    }

    private Task History(bool undo)
    {
        // Undo during a stroke or live edit only drops that edit.
        if (undo && Canvas.CancelEdit()) return Task.CompletedTask;
        if (undo) ActiveDocument.History.Undo();
        else if (!Canvas.EditOpen) ActiveDocument.History.Redo();
        return Task.CompletedTask;
    }

    private Task Deselect()
    {
        // With an edit open, Enter and Ctrl+D finish it and leave the selection alone.
        if (Canvas.Stroking || Canvas.Tool?.HasLiveEdit == true) Canvas.FinishEdit();
        else ActiveDocument.Deselect();
        return Task.CompletedTask;
    }

    private void ZoomToSelection()
    {
        var b = ActiveDocument.Selection.Bounds;
        Canvas.ZoomToRect(new Rect(b.X, b.Y, b.Width, b.Height));
    }
}
