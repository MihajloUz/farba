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
    private readonly StackPanel _layerList = new() { Spacing = 2 };
    private readonly Button[] _swatches = new Button[2];
    private readonly Slider[] _channels = new Slider[4];
    private readonly TextBox _hex = new() { MaxLength = 7, FontSize = 12 };
    private bool _syncingColor;
    private bool _secondaryActive;

    private Control ToolsBody()
    {
        // Four across keeps the panel above the colors on a short screen.
        var grid = new WrapPanel { Width = 144 };
        foreach (var tool in ToolCatalog.All)
        {
            var button = new ToggleButton
            {
                Content = Icons.Create(tool.Id), Width = 36, Height = 34, Padding = new Thickness(0),
                Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center, Background = Brushes.Transparent,
            };
            button.IsEnabled = IsToolAvailable(tool.Id);
            // The theme fills a disabled toggle grey, which looks like the selected tool.
            button.Resources["ToggleButtonBackgroundDisabled"] = Brushes.Transparent;
            if (!button.IsEnabled) button.Opacity = 0.35;
            ToolTip.SetTip(button, $"{tool.Name} ({tool.Key})");
            button.Click += (_, _) => SelectTool(tool.Id);
            _toolButtons[tool.Id] = button;
            grid.Children.Add(button);
        }
        return grid;
    }

    private Control HistoryBody()
    {
        var redo = Icons.Button("redo", "Redo", () => Run("edit.redo"), 14);
        _redoControls.Add(redo);
        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { Icons.Button("undo", "Undo", () => Run("edit.undo"), 14), redo },
        };
        DockPanel.SetDock(buttons, Dock.Bottom);
        var list = new ScrollViewer { Content = _historyList };
        list.AddHandler(PointerPressedEvent, (_, _) => _historyHeld = true, handledEventsToo: true);
        list.AddHandler(PointerReleasedEvent, (_, _) => _historyHeld = false, handledEventsToo: true);
        list.AddHandler(PointerCaptureLostEvent, (_, _) => _historyHeld = false, handledEventsToo: true);
        return new DockPanel
        {
            Width = 190, Height = 150,
            Children = { buttons, list },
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
            var row = new Button
            {
                Content = i < 0 ? (ActiveTab.Path is null ? "New image" : "Opened image") : entries[i].Name,
                HorizontalAlignment = HorizontalAlignment.Stretch, Focusable = false, FontSize = 12,
                Background = Brushes.Transparent,
                Opacity = target > position ? .45 : 1,
            };
            if (target == position) row.Paint(Button.BackgroundProperty, "Selected");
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
            var button = Icons.Button(icon, $"{tip}. Ctrl-click goes all the way.", () => { }, 14);
            button.AddHandler(PointerReleasedEvent, (_, e) =>
                MoveActiveLayer(direction, e.KeyModifiers.HasFlag(KeyModifiers.Control)), handledEventsToo: true);
            return button;
        }

        var buttons = new WrapPanel
        {
            Children =
            {
                Icons.Button("add", "Add layer", () => Run("layers.add"), 14),
                Icons.Button("delete", "Delete layer", () => Run("layers.delete"), 14),
                Icons.Button("duplicate", "Duplicate layer", () => Run("layers.duplicate"), 14),
                Icons.Button("merge", "Merge down", () => Run("layers.merge"), 14),
                Move("up", "Move up", 1),
                Move("down", "Move down", -1),
                Icons.Button("properties", "Properties", () => Run("layers.properties"), 14),
            },
        };
        DockPanel.SetDock(buttons, Dock.Bottom);
        return new DockPanel
        {
            Width = 190, Height = 190,
            Children = { buttons, new ScrollViewer { Content = _layerList } },
        };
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
        for (var i = document.Layers.Count - 1; i >= 0; i--)
        {
            var index = i;
            var layer = document.Layers[i];
            var visible = new CheckBox { IsChecked = layer.Visible, Focusable = false, MinWidth = 0 };
            visible.IsCheckedChanged += (_, _) => Act(() =>
            {
                // Also raised when a refresh ticks the box to match the layer.
                if (visible.IsChecked == layer.Visible) return Task.CompletedTask;
                ActiveDocument.SetLayerProperties(index, Properties(layer) with { Visible = visible.IsChecked == true });
                return Task.CompletedTask;
            });
            var thumbnail = new Image { Width = 36, Height = 28, Source = LayerThumbnail(layer) };
            var row = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch, Focusable = false,
                Background = Brushes.Transparent, Padding = new Thickness(4, 2),
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal, Spacing = 6,
                    Children =
                    {
                        visible, thumbnail,
                        new TextBlock { Text = layer.Name, FontSize = 12, VerticalAlignment = VerticalAlignment.Center },
                    },
                },
            };
            if (i == document.ActiveLayerIndex) row.Paint(Button.BackgroundProperty, "Selected");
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
            var row = (Button)_layerList.Children[_rowsFor.Length - 1 - i];
            var content = (StackPanel)row.Content!;
            ((CheckBox)content.Children[0]).IsChecked = layer.Visible;
            ((Image)content.Children[1]).Source = LayerThumbnail(layer);
            ((TextBlock)content.Children[2]).Text = layer.Name;
            if (i == document.ActiveLayerIndex) row.Paint(Button.BackgroundProperty, "Selected");
            else row.Background = Brushes.Transparent;
        }
    }

    private static LayerProperties Properties(Layer layer) =>
        new(layer.Name, layer.Visible, layer.Opacity, layer.BlendMode);

    private static Avalonia.Media.Imaging.WriteableBitmap LayerThumbnail(Layer layer) =>
        Bitmaps.FromSurface(Thumbnails.Shrink(layer.Surface, 36, 28));

    private Bgra ColorOf(bool secondary) => secondary ? Context.Secondary : Context.Primary;

    private void SetColor(bool secondary, Bgra color)
    {
        if (secondary) Context.Secondary = color;
        else Context.Primary = color;
    }

    private Control ColorsBody()
    {
        var wheel = new ColorWheel();
        wheel.Current = other => ColorOf(_secondaryActive != other);
        wheel.Picked += (color, other) => SetColor(_secondaryActive != other, color);

        for (var i = 0; i < 2; i++)
        {
            var secondary = i == 1;
            var swatch = new Button
            {
                Width = 34, Height = 34, Focusable = false, BorderThickness = new Thickness(2),
            };
            ToolTip.SetTip(swatch, secondary ? "Secondary color" : "Primary color");
            swatch.Click += (_, _) => { _secondaryActive = secondary; RefreshColors(); };
            _swatches[i] = swatch;
        }
        var reset = new Button { Content = "Reset", FontSize = 11, Focusable = false };
        reset.Click += (_, _) =>
        {
            Context.Primary = new Bgra(0, 0, 0, 255);
            Context.Secondary = new Bgra(255, 255, 255, 255);
        };
        var slots = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 6,
            Children = { _swatches[0], _swatches[1], Icons.Button("swap", "Swap colors (X)", SwapColors, 14), reset },
        };

        var more = new StackPanel();
        string[] names = ["R", "G", "B", "A"];
        for (var i = 0; i < 4; i++)
        {
            var slider = new Slider { Minimum = 0, Maximum = 255, Width = 150 };
            slider.ValueChanged += (_, _) =>
            {
                if (_syncingColor) return;
                byte V(int n) => (byte)Math.Round(_channels[n].Value);
                SetColor(_secondaryActive, new Bgra(V(2), V(1), V(0), V(3)));
            };
            _channels[i] = slider;
            more.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal, Height = 30, Spacing = 4,
                Children = { new TextBlock { Text = names[i], Width = 12, FontSize = 11, VerticalAlignment = VerticalAlignment.Center }, slider },
            });
        }
        _hex.TextChanged += (_, _) =>
        {
            if (_syncingColor || !Color.TryParse("#" + _hex.Text?.TrimStart('#'), out var c)) return;
            if (_hex.Text!.TrimStart('#').Length == 6)
                SetColor(_secondaryActive, new Bgra(c.B, c.G, c.R, ColorOf(_secondaryActive).A));
        };
        more.Children.Add(_hex);

        Context.ColorsChanged += RefreshColors;
        return new StackPanel
        {
            Width = 190, Spacing = 6,
            Children = { slots, wheel, new Expander { Header = "More", Content = more, Focusable = false } },
        };
    }

    private void SwapColors() => (Context.Primary, Context.Secondary) = (Context.Secondary, Context.Primary);

    private void RefreshColors()
    {
        _syncingColor = true;
        for (var i = 0; i < 2; i++)
        {
            var c = ColorOf(i == 1);
            var fill = new SolidColorBrush(Color.FromArgb(c.A, c.R, c.G, c.B));
            _swatches[i].Background = fill;
            _swatches[i].Resources["ButtonBackgroundPointerOver"] = fill;
            _swatches[i].Paint(TemplatedControl.BorderBrushProperty, (i == 1) == _secondaryActive ? "Accent" : "Line");
        }
        var active = ColorOf(_secondaryActive);
        byte[] values = [active.R, active.G, active.B, active.A];
        for (var i = 0; i < 4; i++) _channels[i].Value = values[i];
        var hex = $"{active.R:X2}{active.G:X2}{active.B:X2}";
        if (!_hex.IsFocused) _hex.Text = hex;
        _syncingColor = false;
    }
}
