using Avalonia.VisualTree;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Palitra.Core;

namespace Palitra.App;

public sealed partial class MainWindow : Window
{
    private readonly IBackend _backend;
    private readonly IDialogs _dialogs;
    private readonly IImageClipboard _clipboard;
    private readonly List<ImageTab> _tabs = [];
    private readonly Dictionary<string, FloatingPanel> _panels = [];
    private readonly Dictionary<string, ITool?> _toolInstances = [];
    private readonly StackPanel _tabStrip = new() { Orientation = Orientation.Horizontal, Spacing = 2 };
    private readonly WrapPanel _options = new() { VerticalAlignment = VerticalAlignment.Top };
    /// <summary>The active options, on top of an invisible copy of every tool's.</summary>
    private readonly Grid _optionsArea = new();
    private readonly ComboBox _toolList = new() { Name = "ToolList", Classes = { "flat" }, Focusable = false };
    private readonly TextBlock _hint = Status();

    /// <summary>Lit while a tool still has an edit that can be adjusted.</summary>
    public Button FinishButton { get; } = new()
    {
        Classes = { "flat" }, Focusable = false, IsEnabled = false, Padding = new Thickness(4, 2),
        Content = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 4,
            Children = { Icons.Create("check"), new TextBlock { Text = "Finish", VerticalAlignment = VerticalAlignment.Center } },
        },
    };
    private readonly TextBlock _size = Status();
    private readonly TextBlock _position = Status();
    private readonly TextBlock _angle = Status();
    private readonly TextBox _zoomBox = new()
    {
        Width = 46, MinWidth = 0, MinHeight = 0, Height = 20, Padding = new Thickness(3, 1), BorderThickness = default,
        Background = Brushes.Transparent, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
    };
    private readonly Slider _zoomSlider = new()
    {
        Width = 90, Minimum = 0, Maximum = 1, Focusable = false, VerticalAlignment = VerticalAlignment.Center,
    };
    private ImageTab? _active;
    private bool _syncing;
    private bool _refreshQueued;

    public MainWindow(IBackend backend, IDialogs dialogs, IImageClipboard clipboard, RecentFiles? recent = null)
    {
        Recent = recent ?? new RecentFiles();
        _backend = backend;
        _dialogs = dialogs;
        _clipboard = clipboard;
        Canvas = new CanvasView();
        Context = new ToolContext(Blank(800, 600));
        MinWidth = 720;
        MinHeight = 480;
        Width = 1280;
        Height = 820;
        this.Paint(BackgroundProperty, "Chrome").Paint(ForegroundProperty, "Ink");

        SetUpFrame();
        BuildCommands();
        Content = Layout();

        Canvas.PointerAt += p => _position.Text = p is { } at ? $"{Unit.Show(at.X)}, {Unit.Show(at.Y)}" : "";
        Canvas.ViewChanged += RefreshZoom;
        Canvas.ViewChanged += FadePanels;
        Context.SettingsChanged += Canvas.InvalidateVisual;
        Canvas.StrokeEnded += AfterStroke;
        Canvas.ToolUsed += UpdateRedo;
        Canvas.ToolUsed += ShowAngle;
        Canvas.ToolFailed += e => Guard(() => _dialogs.ShowError($"The tool stopped with an error. {e.Message}"));
        Context.SettingsChanged += RefreshSoon;
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Bubble);
        // Focus navigation takes Tab and the arrows before they bubble, so they are read on the way down.
        AddHandler(KeyDownEvent, (s, e) =>
        {
            var tab = e.Key == Key.Tab && e.KeyModifiers.HasFlag(KeyModifiers.Control);
            var arrow = e.Key is Key.Left or Key.Right or Key.Up or Key.Down
                && FocusManager?.GetFocusedElement() is null or CanvasView or MainWindow;
            if (tab || arrow) OnKey(s, e);
        }, RoutingStrategies.Tunnel);
        AddHandler(TextInputEvent, OnTextInput, RoutingStrategies.Bubble);
        AddHandler(KeyUpEvent, (_, e) => { if (e.Key == Key.Space) Canvas.SpaceHeld = false; }, RoutingStrategies.Tunnel);
        Deactivated += (_, _) => Canvas.SpaceHeld = false;
        DragDrop.SetAllowDrop(this, true);
        DragDrop.AddDropHandler(this, OnDrop);

        _reporter = this;
        Dispatcher.UIThread.UnhandledException += OnUnhandled;
        Closed += (_, _) => Dispatcher.UIThread.UnhandledException -= OnUnhandled;
        AddTab(Context.Document, null);
        SelectTool("brush");
        ActualThemeVariantChanged += (_, _) => Canvas.InvalidateVisual();
    }

    public CanvasView Canvas { get; }
    public ToolContext Context { get; }
    public string ToolId { get; private set; } = "";
    public int TabCount => _tabs.Count;
    /// <summary>The menu item, tool bar button and History button that redo.</summary>
    public IReadOnlyList<Control> RedoControls => _redoControls;

    private readonly List<Control> _redoControls = [];

    /// <summary>The engine would cancel an open edit under the tool, so redo waits for it to end.</summary>
    private void UpdateRedo()
    {
        var history = ActiveDocument.History;
        foreach (var control in _redoControls) control.IsEnabled = !Canvas.EditOpen && history.CanRedo;
        foreach (var control in _selectionControls) control.IsEnabled = !ActiveDocument.Selection.IsEmpty;
        foreach (var control in _undoControls) control.IsEnabled = Canvas.EditOpen || history.CanUndo;
    }
    public string AngleText => _angle.Text ?? "";
    /// <summary>The active tool's settings.</summary>
    public IReadOnlyList<Control> OptionControls => [.. _options.Children];
    public Control OptionsBar { get; private set; } = null!;

    public void SetOptionTextSize(double size)
    {
        foreach (var control in _options.GetVisualDescendants().OfType<Control>())
        {
            if (control is TextBlock text) text.FontSize = size;
            if (control is Avalonia.Controls.Primitives.TemplatedControl templated) templated.FontSize = size;
        }
    }
    public IEnumerable<string> CommandIds => _commands.Keys;
    public IReadOnlyList<ImageTab> Tabs => _tabs;
    public IReadOnlyList<Control> TabCards => _tabStrip.Children;
    public Document ActiveDocument => ActiveTab.Document;

    /// <summary>Puts a document in the first tab, replacing the blank one. Used for the sample picture.</summary>
    public void ShowSample(Document document)
    {
        var blank = ActiveTab;
        _untitled = 0;
        AddTab(document, null);
        _tabs.Remove(blank);
        RefreshAll();
    }
    private ImageTab ActiveTab => _active!;
    public event Action<string>? CommandRan;

    public void OpenWhenShown(string path) => Opened += (_, _) => Guard(() => Open(path));

    private static TextBlock Status() => new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };

    // Layout

    private Control Layout()
    {
        var top = new StackPanel { Children = { TopRows(), OptionsRow() } };
        DockPanel.SetDock(top, Dock.Top);
        var status = StatusRow();
        DockPanel.SetDock(status, Dock.Bottom);

        var overlay = new Canvas();
        void AddPanel(string id, string title, Corner corner, Control body, double height = 0, double width = double.NaN)
        {
            var panel = new FloatingPanel(title, corner, body, height, width);
            panel.SizeChanged += (_, _) => panel.Place();
            panel.Moved += FadePanels;
            panel.PropertyChanged += (_, e) =>
            {
                if (e.Property == IsVisibleProperty) _panelToggles[id].IsChecked = panel.IsVisible;
            };
            _panels[id] = panel;
            overlay.Children.Add(panel);
        }
        AddPanel("tools", "Tools", Corner.TopLeft, ToolsBody(), width: 52);
        AddPanel("history", "History", Corner.TopRight, HistoryBody(), 345);
        AddPanel("layers", "Layers", Corner.BottomRight, LayersBody(), 315);
        AddPanel("colors", "Colors", Corner.BottomLeft, ColorsBody());
        overlay.SizeChanged += (_, e) =>
        {
            var room = e.NewSize.Height - 3 * FloatingPanel.Gap;
            _panels["layers"].FitHeight(Math.Max(room - 345, room / 2));
            _panels["history"].FitHeight(room - Math.Min(315, Math.Max(room - 345, room / 2)));
            foreach (var panel in _panels.Values) panel.Place();
        };
        overlay.ClipToBounds = true;

        return new DockPanel { Children = { top, status, WithRulers(new Grid { Children = { Canvas, new SelectionView(Canvas), overlay } }) } };
    }

    private MenuItem Item(string id)
    {
        var command = _commands[id];
        var item = new MenuItem { Header = MenuTitle(command), InputGesture = command.Keys.FirstOrDefault() };
        if (id.StartsWith("adjust.", StringComparison.Ordinal) || id.StartsWith("effect.", StringComparison.Ordinal) && id != "effect.repeat")
            item.Icon = Icons.Create(id);
        else if (MenuIcons.TryGetValue(id, out var icon)) item.Icon = Marked(id, icon);
        item.Click += (_, _) => Run(id);
        if (id == "edit.redo") _redoControls.Add(item);
        return item;
    }

    private MenuItem Submenu(string title, params string[] ids)
    {
        var menu = new MenuItem { Header = title };
        foreach (var id in ids) menu.Items.Add(id == "-" ? new Separator() : Item(id));
        return menu;
    }

    private Control MenuRow()
    {
        var file = Submenu("_File", "file.new", "file.open", "-", "file.save", "file.saveAs", "file.saveAll", "-", "file.print", "-",
            "file.close", "file.exit");
        file.Items.Insert(2, _recentMenu);
        RefreshRecent();
        var edit = Submenu("_Edit", "edit.undo", "edit.redo", "-", "edit.cut", "edit.copy", "edit.copyMerged",
            "edit.paste", "edit.pasteLayer", "edit.pasteImage", "-", "edit.copySelection", "-", "edit.erase",
            "edit.fill", "edit.invertSelection", "edit.selectAll", "edit.deselect");
        edit.Items.Insert(edit.Items.IndexOf(edit.Items.OfType<MenuItem>().First(i => i.Header is "Copy Selection")) + 1,
            Submenu("Paste Selection", "edit.pasteSelection", "edit.pasteSelection.add",
                "edit.pasteSelection.subtract", "edit.pasteSelection.intersect", "edit.pasteSelection.xor"));
        var view = Submenu("_View", "view.zoomIn", "view.zoomOut", "view.zoomWindow", "view.zoomSelection",
            "view.actualSize", "-", "view.pixelGrid", "view.rulers", "-", "view.pixels", "view.inches", "view.centimeters");
        return new Menu
        {
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(1, 0), Background = Brushes.Transparent,
            Items =
            {
                file,
                edit,
                view,
                Submenu("_Image", "image.crop", "image.resize", "image.canvasSize", "-", "image.flipHorizontal",
                    "image.flipVertical", "-", "image.rotateCw", "image.rotateCcw", "image.rotate180", "-",
                    "image.flatten"),
                Submenu("_Layers", "layers.add", "layers.delete", "layers.duplicate", "layers.merge",
                    "layers.visibility", "layers.import", "-", "layers.flipHorizontal", "layers.flipVertical",
                    "layers.rotate180", "-", "layers.goTop", "layers.goAbove", "layers.goBelow", "layers.goBottom",
                    "-", "layers.properties"),
                AdjustmentsMenu(),
                EffectsMenu(),
            },
        };
    }

    private Control OptionsRow()
    {
        _toolList.ItemsSource = ToolCatalog.WindowOrder.Where(t => IsToolAvailable(t.Id)).ToList();
        _toolList.ItemTemplate = new FuncDataTemplate<ToolInfo>((tool, _) => tool is null ? null : new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 12,
            Children = { Icons.Create(tool.Id), new TextBlock { Text = tool.Name, VerticalAlignment = VerticalAlignment.Center } },
        });
        _toolList.SelectionBoxItemTemplate = new FuncDataTemplate<ToolInfo>((tool, _) => tool is null ? null : Icons.Create(tool.Id));
        _toolList.SelectionChanged += (_, _) =>
        {
            if (!_syncing && _toolList.SelectedItem is ToolInfo tool) SelectTool(tool.Id);
        };
        ToolTip.SetTip(FinishButton, "Finish the current edit (Enter)");
        FinishButton.Click += (_, _) => Run("tool.finish");
        _optionsArea.Children.Add(_options);
        // Built after the first frame, to keep it out of the startup time.
        Dispatcher.UIThread.Post(ReserveOptionRoom, DispatcherPriority.Background);
        var picker = Cell(new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 2,
            Children = { new TextBlock { Text = "Tool:", VerticalAlignment = VerticalAlignment.Center }, _toolList, ToolOptions.Bar() },
        });
        return OptionsBar = new Border
        {
            BorderThickness = new Thickness(0, 0, 0, 1),
            MinHeight = 28, Padding = new Thickness(8, 0, 4, 1), HorizontalAlignment = HorizontalAlignment.Stretch,
            Child = new DockPanel { Children = { picker, _optionsArea } },
        }.Paint(Border.BorderBrushProperty, "FrameLine");
    }

    private static double FromSlider(double t) =>
        Viewport.Steps[0] * Math.Pow(Viewport.Steps[^1] / Viewport.Steps[0], t);

    private static double ToSlider(double zoom) =>
        Math.Log(zoom / Viewport.Steps[0]) / Math.Log(Viewport.Steps[^1] / Viewport.Steps[0]);

    /// <summary>Where the visible panels sit over the canvas.</summary>
    public IEnumerable<Rect> PanelBounds => _panels.Values.Where(p => p.IsVisible)
        .Select(p => new Rect(Avalonia.Controls.Canvas.GetLeft(p), Avalonia.Controls.Canvas.GetTop(p),
            p.Bounds.Width, p.Bounds.Height));

    /// <summary>Panels over the picture turn see-through.</summary>
    private void FadePanels()
    {
        if (_active is null) return;
        var picture = new Rect(_active.View.Offset, new Size(ActiveDocument.Width, ActiveDocument.Height) * _active.View.Zoom);
        foreach (var panel in _panels.Values) panel.Covers = panel.Frame.Intersects(picture);
    }

    // Recent files

    private readonly MenuItem _recentMenu = new() { Header = "Open _recent" };

    public RecentFiles Recent { get; }

    /// <summary>The menu entries for recent files, newest first.</summary>
    public IReadOnlyList<MenuItem> RecentEntries => _recentMenu.Items.OfType<MenuItem>().ToList();

    private void Remember(ImageTab tab)
    {
        var path = tab.Path!;
        Recent.Add(path);
        if (Recent.Thumbnail(path) is { } file)
        {
            try
            {
                Canvas.Refresh();
                tab.Compose();
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
                using var picture = tab.Thumbnail(48);
                picture.Save(file, new PngBitmapEncoderOptions());
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // The entry is still useful without its picture.
            }
        }
        RefreshRecent();
    }

    private void RefreshRecent()
    {
        _recentMenu.Items.Clear();
        foreach (var path in Recent.Paths)
        {
            // An underscore in a header marks an access key, so file names have theirs doubled.
            var item = new MenuItem { Header = System.IO.Path.GetFileName(path).Replace("_", "__") };
            ToolTip.SetTip(item, path);
            if (Recent.Thumbnail(path) is { } file && File.Exists(file))
            {
                try { item.Icon = new Image { Source = new Bitmap(file), Width = 32, Height = 24 }; }
                catch (Exception) { /* A damaged picture is left out. */ }
            }
            item.Click += (_, _) => Act(() => Open(path));
            _recentMenu.Items.Add(item);
        }
        var clear = new MenuItem { Header = "_Clear list", IsEnabled = Recent.Paths.Count > 0 };
        clear.Click += (_, _) => Act(() => { Recent.Clear(); RefreshRecent(); return Task.CompletedTask; });
        _recentMenu.Items.Add(new Separator());
        _recentMenu.Items.Add(clear);
    }

    // Commands and input

    public void Run(string id)
    {
        if (!_busy) Guard(() => Execute(id));
    }

    private Task Execute(string id)
    {
        var command = _commands[id];
        CommandRan?.Invoke(id);
        if (TextCommand(id) is { } onText) return onText;
        // A tool must not touch its edit after the document changed under it, so the edit is
        // committed first. Undo drops it instead, and Deselect decides for itself.
        // A stroke in progress is always committed first. Redo must not commit: that would
        // throw away the very steps it is meant to bring back.
        if (id is not ("edit.undo" or "edit.redo" or "edit.deselect") && (Canvas.Stroking || !LeavesEditOpen.Contains(id)))
            Canvas.FinishEdit();
        return command.Run();
    }

    /// <summary>The way in for panel, tab and menu actions that are not commands.</summary>
    private void Act(Func<Task> action)
    {
        if (!_busy) Guard(() =>
        {
            Canvas.FinishEdit();
            return action();
        });
    }

    /// <summary>The window that reports errors nothing else caught.</summary>
    private static MainWindow? _reporter;
    private bool _reporting;

    private async void OnUnhandled(object? sender, DispatcherUnhandledExceptionEventArgs e)
    {
        if (e.Handled || _reporter != this) return;
        e.Handled = true;
        if (_reporting) return;
        _reporting = true;
        try
        {
            // The open edit is the likeliest culprit, and it must not stop a later save.
            Canvas.CancelEdit();
            await _dialogs.ShowError($"Something went wrong: {e.Exception.Message} Save your work and restart.");
        }
        finally
        {
            _reporting = false;
        }
    }

    /// <summary>Runs an action, reports what went wrong and brings the panels up to date.</summary>
    private async void Guard(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception e)
        {
            await _dialogs.ShowError(e.Message);
        }
        RefreshAll();
    }

    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (e.Handled || _busy) return;
        var modifiers = e.KeyModifiers;
        var typing = FocusManager?.GetFocusedElement() is TextBox;
        if (typing && (modifiers & (KeyModifiers.Control | KeyModifiers.Alt)) == 0 && e.Key is < Key.F1 or > Key.F12)
            return;
        if (!typing && TextKeyDown(e)) return;

        if (e.Key == Key.Space)
        {
            Canvas.SpaceHeld = true;
            e.Handled = true;
        }
        else if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down)
        {
            e.Handled = Arrow(e.Key, modifiers);
        }
        else if (_commands.Values.FirstOrDefault(c => c.Keys.Any(k => k.Key == e.Key && k.KeyModifiers == modifiers)) is { } command)
        {
            e.Handled = true;
            Run(command.Id);
        }
        else if (e.Key is >= Key.A and <= Key.Z && (modifiers & ~KeyModifiers.Shift) == 0)
        {
            var letter = (char)('A' + (e.Key - Key.A));
            if (ToolCatalog.All.All(t => t.Key != letter)) return;
            e.Handled = true;
            SelectTool(ToolCatalog.Next(letter, ToolId, modifiers == KeyModifiers.Shift, IsToolAvailable));
        }
    }

    private bool Arrow(Key key, KeyModifiers modifiers)
    {
        if ((modifiers & ~KeyModifiers.Control) != 0) return false;
        var step = modifiers == KeyModifiers.Control ? 10 : 1;
        var (dx, dy) = key switch
        {
            Key.Left => (-step, 0),
            Key.Right => (step, 0),
            Key.Up => (0, -step),
            _ => (0, step),
        };
        if (Canvas.SpaceHeld || ToolId == "pan")
        {
            Canvas.Scroll(-dx * 40, -dy * 40);
            return true;
        }
        if (Canvas.Tool?.Nudge(dx, dy) != true) return false;
        RefreshAll();
        return true;
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        var paths = e.DataTransfer.TryGetFiles()?.Select(f => f.TryGetLocalPath()).OfType<string>().ToList();
        if (paths is null || _busy) return;
        Guard(async () =>
        {
            Canvas.FinishEdit();
            foreach (var path in paths) await Open(path);
        });
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (_busy) e.Cancel = true;
        if (e.Cancel || _closeConfirmed) return;
        Canvas.FinishEdit();
        if (!_tabs.Any(t => t.IsDirty)) return;
        e.Cancel = true;
        // Posted so that Close() is not called again from inside this event.
        if (!_asking) Dispatcher.UIThread.Post(() => Guard(ConfirmClose));
    }

    // Tools and tabs

    public void SelectTool(string id)
    {
        if (ToolId == id || !IsToolAvailable(id)) return;
        Canvas.FinishEdit();
        _previousTool = ToolId;
        ToolId = Canvas.ToolId = id;
        Canvas.Tool = ToolFor(id);
        RefreshOptions();
        RefreshAll();
    }

    private string _previousTool = "";

    /// <summary>Zoom and pan belong to the app. The rest exist once the engine builds them.</summary>
    public bool IsToolAvailable(string id) => id is "zoom" or "pan" || ToolFor(id) is not null;

    private ITool? ToolFor(string id)
    {
        if (!_toolInstances.TryGetValue(id, out var tool))
            _toolInstances[id] = tool = _backend.CreateTool(id, Context);
        return tool;
    }

    private void ShowAngle() =>
        _angle.Text = Canvas.Tool?.Angle is { } angle ? $"Angle {angle:0.#}°" : "";

    private void AfterStroke()
    {
        if (ToolId == "color-picker" && Context.AfterPick != AfterPick.Stay)
            SelectTool(Context.AfterPick == AfterPick.Pencil ? "pencil" : _previousTool);
        RefreshAll();
    }

    private void Show(ImageTab tab)
    {
        // Only open images can be shown: edits to any other would never be asked about.
        if (_active == tab || !_tabs.Contains(tab)) return;
        Canvas.FinishEdit();
        _active = tab;
        Context.Document = tab.Document;
        Canvas.Tab = tab;
        RefreshAll();
    }

    private Task SwitchBy(int by)
    {
        Show(_tabs[(_tabs.IndexOf(ActiveTab) + by + _tabs.Count) % _tabs.Count]);
        return Task.CompletedTask;
    }

    private Task MoveTab(int by)
    {
        var from = _tabs.IndexOf(ActiveTab);
        var to = Math.Clamp(from + by, 0, _tabs.Count - 1);
        var tab = ActiveTab;
        _tabs.RemoveAt(from);
        _tabs.Insert(to, tab);
        return Task.CompletedTask;
    }

    // Refreshing

    /// <summary>Many invalidations during one stroke lead to a single refresh.</summary>
    private void RefreshSoon()
    {
        if (_refreshQueued || Canvas.Stroking) return;
        _refreshQueued = true;
        Dispatcher.UIThread.Post(() => { _refreshQueued = false; RefreshAll(); }, DispatcherPriority.Background);
    }

    private void RefreshAll()
    {
        if (_active is null || ToolId == "") return;
        Canvas.Refresh();
        RefreshTabs();
        RefreshHistory();
        RefreshLayers();
        RefreshColors();
        RefreshZoom();
        UpdateRedo();
        foreach (var (id, button) in _toolButtons) button.IsChecked = id == ToolId;
        if (_hintIcon.Tag as string != ToolId) (_hintIcon.Tag, _hintIcon.Content) = (ToolId, Icons.Create(ToolId));
        _hint.Text = ToolCatalog.Get(ToolId).Hint;
        if (_gridToggle is not null) _gridToggle.IsChecked = Canvas.PixelGrid;
        FinishButton.IsEnabled = Canvas.Tool?.HasLiveEdit == true;
        ShowAngle();
        _size.Text = $"{Unit.Show(ActiveDocument.Width)} × {Unit.Show(ActiveDocument.Height)}";
        ShowMarks();
        Title = _title.Text = $"{(ActiveTab.IsDirty ? "*" : "")}{ActiveTab.Name} - {AppInfo.Name} {AppInfo.Version}";
        Canvas.InvalidateVisual();
    }

    private void RefreshOptions()
    {
        _syncing = true;
        _toolList.SelectedItem = ToolCatalog.Get(ToolId);
        _syncing = false;
        _options.Children.Clear();
        _finishCell ??= Cell(new StackPanel
            { Orientation = Orientation.Horizontal, Children = { ToolOptions.Bar(), FinishButton } });
        _options.Children.AddRange(ToolOptions.For(ToolId, Context, () => Dispatcher.UIThread.Post(RefreshOptions))
            .Select(Cell));
        _options.Children.Add(_finishCell);
    }

    /// <summary>The Finish button, which follows the settings of every tool.</summary>
    private Control? _finishCell;

    private static Control Cell(Control item)
    {
        item.VerticalAlignment = VerticalAlignment.Center;
        return new Border { MinHeight = 27, Child = item, Tag = item.Tag, VerticalAlignment = VerticalAlignment.Top };
    }

    /// <summary>
    /// Makes the bar as tall as the longest set of options needs at this width and text size,
    /// so that all of them show and switching tools does not move the canvas.
    /// </summary>
    private void ReserveOptionRoom()
    {
        foreach (var tool in ToolCatalog.All)
        {
            var room = new WrapPanel
            {
                VerticalAlignment = VerticalAlignment.Top, Opacity = 0, IsHitTestVisible = false, IsEnabled = false,
            };
            room.Children.AddRange(ToolOptions.For(tool.Id, Context, () => { }).Select(Cell));
            room.Children.Add(new Border { Width = 80, Height = 27 });
            _optionsArea.Children.Insert(0, room);
        }
    }

    private void RefreshZoom()
    {
        if (_active is null) return;
        _syncing = true;
        Context.ImagePixelsPerScreenPixel = 1 / _active.View.Zoom;
        _zoomBox.Text = $"{_active.View.Zoom * 100:0.#}%";
        _zoomSlider.Value = ToSlider(_active.View.Zoom);
        _syncing = false;
    }

    private void RefreshTabs()
    {
        _tabStrip.Children.Clear();
        foreach (var tab in _tabs)
        {
            var card = ImageCard(tab);
            ((Button)card).Click += (_, _) => Show(tab);
            card.PointerReleased += (_, e) =>
            {
                if (e.InitialPressMouseButton == MouseButton.Middle) Act(() => CloseTab(tab));
            };
            MakeTabDraggable(card, tab);
            _tabStrip.Children.Add(card);
        }
    }

    private void MakeTabDraggable(Control card, ImageTab tab)
    {
        double? start = null;
        card.AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (e.GetCurrentPoint(card).Properties.IsLeftButtonPressed) start = e.GetPosition(_tabStrip).X;
        }, handledEventsToo: true);
        card.AddHandler(PointerReleasedEvent, (_, e) =>
        {
            if (start is not { } from) return;
            start = null;
            var x = e.GetPosition(_tabStrip).X;
            if (_busy || Math.Abs(x - from) < 6) return;
            // It goes after every other tab whose middle the mouse has passed.
            var to = _tabStrip.Children.Count(c => c != card && c.Bounds.Center.X < x);
            _tabs.Remove(tab);
            _tabs.Insert(to, tab);
            RefreshAll();
        }, handledEventsToo: true);
    }

    private ContextMenu TabMenu(ImageTab tab)
    {
        MenuItem Entry(string title, Func<Task> run)
        {
            var item = new MenuItem { Header = title };
            item.Click += (_, _) => Act(run);
            return item;
        }
        var folder = Entry("Open folder", () => _dialogs.OpenFolder(System.IO.Path.GetDirectoryName(tab.Path)!));
        folder.IsEnabled = tab.Path is not null;
        var copyPath = Entry("Copy path", async () => { if (Clipboard is { } c) await c.SetTextAsync(tab.Path); });
        copyPath.IsEnabled = tab.Path is not null;
        return new ContextMenu
        {
            Items =
            {
                copyPath,
                folder,
                Entry("Save", () => Save(tab)),
                Entry("Save as…", () => SaveAs(tab)),
                Entry("Close", () => CloseTab(tab)),
            },
        };
    }
}
