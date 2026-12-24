using Avalonia.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Palitra.Core;

namespace Palitra.App;

public sealed partial class MainWindow
{
    private readonly Dictionary<string, ToggleButton> _toolButtons = [];
    private readonly StackPanel _historyList = new();
    private readonly StackPanel _layerList = new();
    private readonly List<(CheckBox Visible, Image Picture, TextBlock Name)> _layerParts = [];

    private Control ToolsBody()
    {
        var grid = new WrapPanel { Width = 48, Margin = new Thickness(1, 0) };
        foreach (var tool in ToolCatalog.WindowOrder)
        {
            var button = new ToggleButton
            {
                Content = Icons.Create(tool.Id == "shapes" ? "shapes-wide" : tool.Id), Height = 25, Padding = default, Focusable = false,
                // The last one stands alone in the middle.
                Width = tool.Id == "shapes" ? 48 : 24, IsEnabled = IsToolAvailable(tool.Id),
            };
            ToolTip.SetTip(button, $"{tool.Name} ({tool.Key})");
            button.Click += (_, _) => SelectTool(tool.Id);
            _toolButtons[tool.Id] = button;
            grid.Children.Add(button);
        }
        return grid;
    }

    /// <summary>The strip of buttons along the bottom of a panel.</summary>
    private static Control Footer(params Control[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.AddRange(buttons);
        var footer = new Border { Child = row, Height = 25, Padding = new Thickness(1, 0) }
            .Paint(Border.BackgroundProperty, "PanelHead");
        DockPanel.SetDock(footer, Dock.Bottom);
        return footer;
    }

    /// <summary>The picture beside a history step, chosen by the words in its name.</summary>
    private static string StepIcon(string name)
    {
        (string Word, string Icon)[] icons =
        [
            ("new image", "new"), ("open image", "open"), ("clone", "clone-stamp"), ("recolor", "recolor"),
            ("magic", "magic-wand"), ("lasso", "select-lasso"), ("ellipse select", "select-ellipse"),
            ("move selection", "move-selection"), ("move layer", "up"), ("move", "move-pixels"), ("merge", "merge"),
            ("flatten", "merge"), ("duplicate", "duplicate"), ("add layer", "add"), ("delete layer", "delete"),
            ("deselect", "deselect"), ("crop", "crop"), ("properties", "properties"), ("eras", "eraser"),
            ("paste", "paste"), ("cut", "cut"), ("gradient", "gradient"), ("fill", "fill"), ("brush", "brush"),
            ("pencil", "pencil"), ("text", "text"), ("line", "line"), ("shape", "shapes"), ("select", "select-rectangle"),
            ("resize", "fit"), ("canvas", "fit"), ("rotate", "redo"), ("flip", "swap"),
        ];
        return icons.FirstOrDefault(i => name.Contains(i.Word, StringComparison.OrdinalIgnoreCase)).Icon ?? "properties";
    }

    private Control HistoryBody()
    {
        var redo = Icons.Button("redo", "Redo", () => Run("edit.redo"));
        _redoControls.Add(redo);
        var undo = Icons.Button("undo", "Undo", () => Run("edit.undo"));
        _undoControls.Add(undo);
        var list = new ScrollViewer { Content = _historyList };
        list.AddHandler(PointerPressedEvent, (_, _) => _historyHeld = true, handledEventsToo: true);
        list.AddHandler(PointerReleasedEvent, (_, _) => _historyHeld = false, handledEventsToo: true);
        list.AddHandler(PointerCaptureLostEvent, (_, _) => _historyHeld = false, handledEventsToo: true);
        return new DockPanel
        {
            Width = 175,
            Children = { Footer(undo, redo), list },
        };
    }

    private void RefreshHistory()
    {
        _historyList.Children.Clear();
        var document = ActiveDocument;
        var entries = document.History.Entries;
        var position = document.History.Position;
        for (var i = -1; i < entries.Count; i++)
        {
            var target = i + 1;
            var name = i < 0 ? (ActiveTab.Path is null ? "New Image" : "Open Image") : TitleCase(entries[i].Name);
            var row = new Button
            {
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 3,
                    Children = { Icons.Create(StepIcon(name)), new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center } },
                },
                Classes = { "flat" }, Height = 19, Padding = new Thickness(1, 0), Focusable = false,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
                Opacity = target > position ? .45 : 1,
            };
            row.Classes.Set("selected", target == position);
            // Not through Act: finishing first would clear the undone steps before the rule is applied.
            row.Click += (_, _) => { if (!_busy) Guard(() => JumpTo(target)); };
            _historyList.Children.Add(row);
        }

        var shown = (document, position, entries.Count, position == 0 ? null : (object)entries[position - 1]);
        if (shown == _shownHistory) return;
        _shownHistory = shown;
        // After the new rows have their places. Not while the mouse is holding the list.
        Dispatcher.UIThread.Post(() =>
        {
            if (_historyHeld) return;
            // Looked up now: a later refresh may have replaced the rows.
            var at = ActiveDocument.History.Position;
            if (at >= _historyList.Children.Count) return;
            _historyList.UpdateLayout();
            _historyList.Children[at].BringIntoView();
        }, DispatcherPriority.Background);
    }

    private (Document, int, int, object?) _shownHistory;
    private bool _historyHeld;

    private Task JumpTo(int target)
    {
        var history = ActiveDocument.History;
        if (Canvas.EditOpen)
        {
            // Forward would cancel the edit under the tool. The current row is already where we are.
            if (target >= history.Position) return Task.CompletedTask;
            Canvas.FinishEdit();
        }
        while (history.Position > target && history.CanUndo) history.Undo();
        while (history.Position < target && history.CanRedo) history.Redo();
        return Task.CompletedTask;
    }

    private Control LayersBody()
    {
        Button Move(string icon, string tip, int direction)
        {
            var button = Icons.Button(icon, $"{tip}. Ctrl-click goes all the way.", () => { });
            button.AddHandler(PointerReleasedEvent, (_, e) =>
                MoveActiveLayer(direction, e.KeyModifiers.HasFlag(KeyModifiers.Control)), handledEventsToo: true);
            return button;
        }

        var footer = Footer(
            Icons.Button("add", "Add new layer", () => Run("layers.add")),
            Icons.Button("delete", "Delete layer", () => Run("layers.delete")),
            Icons.Button("duplicate", "Duplicate layer", () => Run("layers.duplicate")),
            Icons.Button("merge", "Merge layer down", () => Run("layers.merge")),
            Move("up", "Move layer up", 1),
            Move("down", "Move layer down", -1),
            Icons.Button("properties", "Properties", () => Run("layers.properties")));
        return new DockPanel { Width = 168, Children = { footer, new ScrollViewer { Content = _layerList } } };
    }

    private void MoveActiveLayer(int direction, bool allTheWay) => Act(() =>
    {
        var document = ActiveDocument;
        var from = document.ActiveLayerIndex;
        var to = allTheWay ? (direction > 0 ? document.Layers.Count - 1 : 0)
            : Math.Clamp(from + direction, 0, document.Layers.Count - 1);
        if (to != from) document.MoveLayer(from, to);
        return Task.CompletedTask;
    });

    /// <summary>The history rows, oldest first.</summary>
    public IReadOnlyList<Control> HistoryRows => _historyList.Children;

    /// <summary>The layer rows, top layer first.</summary>
    public IReadOnlyList<Control> LayerRows => _layerList.Children;

    private int? _draggedLayer;
    private double _dragStart;

    /// <summary>Rows are dragged with the left button. A small wobble still counts as a click.</summary>
    private void MakeDraggable(Control row, int index)
    {
        row.AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (!e.GetCurrentPoint(row).Properties.IsLeftButtonPressed) return;
            _draggedLayer = index;
            _dragStart = e.GetPosition(_layerList).Y;
        }, handledEventsToo: true);
        row.AddHandler(PointerReleasedEvent, (_, e) =>
        {
            if (_draggedLayer is not { } from) return;
            _draggedLayer = null;
            var y = e.GetPosition(_layerList).Y;
            if (Math.Abs(y - _dragStart) < 6) return;
            var above = _layerList.Children.Count(c => c.Bounds.Bottom < y);
            var to = ActiveDocument.Layers.Count - 1 - Math.Min(above, ActiveDocument.Layers.Count - 1);
            if (to != from) Act(() =>
            {
                ActiveDocument.MoveLayer(from, to);
                ActiveDocument.ActiveLayerIndex = to;
                return Task.CompletedTask;
            });
        }, handledEventsToo: true);
    }

    private void RefreshLayers()
    {
        var document = ActiveDocument;
        if (_rowsFor.SequenceEqual(document.Layers))
        {
            UpdateLayerRows(document);
            return;
        }
        _rowsFor = [.. document.Layers];
        _layerList.Children.Clear();
        _layerParts.Clear();
        for (var i = document.Layers.Count - 1; i >= 0; i--)
        {
            var index = i;
            var layer = document.Layers[i];
            var visible = new CheckBox { IsChecked = layer.Visible, Focusable = false };
            visible.IsCheckedChanged += (_, _) => Act(() =>
            {
                // Also raised when a refresh ticks the box to match the layer.
                if (visible.IsChecked == layer.Visible) return Task.CompletedTask;
                ActiveDocument.SetLayerProperties(index, Properties(layer) with { Visible = visible.IsChecked == true });
                return Task.CompletedTask;
            });
            var picture = new Image { MaxWidth = 42, MaxHeight = 40, Source = LayerThumbnail(layer) };
            var name = new TextBlock
            {
                Text = layer.Name, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(5, 0),
            };
            var frame = new Border { Width = 42, Child = picture };
            DockPanel.SetDock(frame, Dock.Left);
            DockPanel.SetDock(visible, Dock.Right);
            _layerParts.Add((visible, picture, name));
            var row = new Button
            {
                Classes = { "flat" }, Height = 50, Padding = new Thickness(3, 0, 2, 0), Focusable = false,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Content = new DockPanel { Children = { frame, visible, name } },
            };
            row.Classes.Set("selected", i == document.ActiveLayerIndex);
            row.Click += (_, _) => Act(() =>
            {
                ActiveDocument.ActiveLayerIndex = index;
                return Task.CompletedTask;
            });
            row.DoubleTapped += (_, _) => Run("layers.properties");
            MakeDraggable(row, index);
            _layerList.Children.Add(row);
        }
    }

    private Layer[] _rowsFor = [];

    private void UpdateLayerRows(Document document)
    {
        for (var i = 0; i < _rowsFor.Length; i++)
        {
            var layer = _rowsFor[i];
            var at = _rowsFor.Length - 1 - i;
            var (visible, picture, name) = _layerParts[at];
            visible.IsChecked = layer.Visible;
            picture.Source = LayerThumbnail(layer);
            name.Text = layer.Name;
            _layerList.Children[at].Classes.Set("selected", i == document.ActiveLayerIndex);
        }
    }

    private static LayerProperties Properties(Layer layer) =>
        new(layer.Name, layer.Visible, layer.Opacity, layer.BlendMode);

    private static Avalonia.Media.Imaging.WriteableBitmap LayerThumbnail(Layer layer)
    {
        var (width, height) = (layer.Surface.Width, layer.Surface.Height);
        var scale = Math.Min(1, Math.Min(42.0 / width, 40.0 / height));
        return Bitmaps.FromSurface(Thumbnails.Shrink(layer.Surface,
            Math.Max(1, (int)(width * scale)), Math.Max(1, (int)(height * scale))));
    }

    private ColorsView? _colors;

    private Control ColorsBody()
    {
        _colors = new ColorsView(Context);
        _colors.Failed += message => Guard(() => _dialogs.ShowError(message));
        return _colors;
    }

    private void SwapColors() => (Context.Primary, Context.Secondary) = (Context.Secondary, Context.Primary);

    private void RefreshColors() => _colors?.Refresh();
}
