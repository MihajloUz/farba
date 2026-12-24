using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Palitra.App;

/// <summary>The top of the window: title, menus, buttons and the image list, and the status bar.</summary>
public sealed partial class MainWindow
{
    private readonly TextBlock _title = new()
    {
        VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
    };
    private readonly ContentControl _hintIcon = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 1, 0) };
    private readonly List<Control> _undoControls = [];
    /// <summary>Crop and Deselect, which need a selection.</summary>
    private readonly List<Control> _selectionControls = [];
    private readonly Dictionary<string, ToggleButton> _panelToggles = [];
    private ToggleButton? _gridToggle;

    /// <summary>macOS keeps its own title bar: its window buttons belong on the left.</summary>
    private static readonly bool OwnTitle = !OperatingSystem.IsMacOS();

    private void SetUpFrame()
    {
        Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://Palitra.App/Assets/palitra.png")));
        if (!OwnTitle) return;
        WindowDecorations = WindowDecorations.BorderOnly;
        // Some Linux desktops leave a window without a title no border to resize it by.
        if (OperatingSystem.IsLinux()) AddHandler(PointerPressedEvent, ResizeFromEdge, RoutingStrategies.Tunnel);
    }

    private void ResizeFromEdge(object? sender, PointerPressedEventArgs e)
    {
        const double reach = 4;
        if (WindowState != WindowState.Normal || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        var at = e.GetPosition(this);
        var (west, east) = (at.X < reach, at.X >= Bounds.Width - reach);
        var (north, south) = (at.Y < reach, at.Y >= Bounds.Height - reach);
        WindowEdge? edge = (north, south, west, east) switch
        {
            (true, _, true, _) => WindowEdge.NorthWest,
            (true, _, _, true) => WindowEdge.NorthEast,
            (_, true, true, _) => WindowEdge.SouthWest,
            (_, true, _, true) => WindowEdge.SouthEast,
            (true, _, _, _) => WindowEdge.North,
            (_, true, _, _) => WindowEdge.South,
            (_, _, true, _) => WindowEdge.West,
            (_, _, _, true) => WindowEdge.East,
            _ => null,
        };
        if (edge is not { } found) return;
        e.Handled = true;
        BeginResizeDrag(found, e);
    }

    private Control TopRows()
    {
        var grid = new Grid
        {
            RowDefinitions = new RowDefinitions($"{(OwnTitle ? 30 : 0)},28,27"),
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
        }.Paint(Panel.BackgroundProperty, "TitleBar");
        void Put(Control control, int row, int column, int rows = 1)
        {
            Grid.SetRow(control, row);
            Grid.SetColumn(control, column);
            Grid.SetRowSpan(control, rows);
            grid.Children.Add(control);
        }

        // The menus sit on a tab that is open towards the tool bar; its line runs on to the right edge.
        Border Plain(string color) => new Border().Paint(Border.BackgroundProperty, color);
        var below = Plain("Chrome");
        Grid.SetColumnSpan(below, 3);
        Put(below, 2, 0);
        var line = Plain("FrameLine");
        (line.Height, line.VerticalAlignment) = (1, VerticalAlignment.Bottom);
        Grid.SetColumnSpan(line, 3);
        Put(line, 1, 0);
        var menu = new Border { Child = MenuRow(), BorderThickness = new Thickness(1, 1, 1, 0), Margin = new Thickness(3, 0, 0, 0) }
            .Paint(Border.BackgroundProperty, "Chrome").Paint(Border.BorderBrushProperty, "FrameLine");
        Put(menu, 1, 0);
        Put(ToolRow(), 2, 0);
        Put(ImageList(), OwnTitle ? 0 : 1, 1, OwnTitle ? 3 : 2);
        Put(RightButtons(), 1, 2);
        if (OwnTitle)
        {
            using var picture = AssetLoader.Open(new Uri("avares://Palitra.App/Assets/palitra.png"));
            _title.MaxWidth = 300;
            Put(new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 5, Margin = new Thickness(5, 0),
                Children = { new Image { Source = Bitmap.DecodeToWidth(picture, 32), Width = 16, Height = 16 }, _title },
            }, 0, 0);
            Put(WindowButtons(), 0, 2);
            grid.PointerPressed += (_, e) =>
            {
                if (!e.GetCurrentPoint(grid).Properties.IsLeftButtonPressed || e.GetPosition(grid).Y > 30) return;
                if (e.ClickCount == 2) ToggleMaximized();
                else BeginMoveDrag(e);
            };
        }
        return grid;
    }

    private void ToggleMaximized() =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private Control WindowButtons()
    {
        Button Caption(string icon, string tip, Action click)
        {
            var button = Icons.Button(icon, tip, click);
            button.Classes.Add("caption");
            (button.Width, button.Height) = (45, 29);
            return button;
        }
        var close = Caption("exit", "Close", Close);
        close.Classes.Add("close");
        return new StackPanel
        {
            Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top,
            HorizontalAlignment = HorizontalAlignment.Right,
            Children =
            {
                Caption("minimize", "Minimize", () => WindowState = WindowState.Minimized),
                Caption("maximize", "Maximize", ToggleMaximized),
                close,
            },
        };
    }

    /// <summary>The switches for the four small windows, then Settings and Help.</summary>
    private Control RightButtons()
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 4, 0), Spacing = 1,
        };
        foreach (var id in new[] { "tools", "history", "layers", "colors" })
        {
            var command = _commands[$"panel.{id}"];
            var toggle = new ToggleButton
            {
                Content = Icons.Create($"{id}-window"), Width = 23, Height = 22, Padding = default, Focusable = false, IsChecked = true,
            };
            ToolTip.SetTip(toggle, $"{command.Title} ({command.Keys[0]})");
            toggle.Click += (_, _) => Run(command.Id);
            _panelToggles[id] = toggle;
            row.Children.Add(toggle);
        }
        row.Children.Add(new Border { Width = 4 });
        var reset = new MenuItem { Header = "_Reset windows" };
        reset.Click += (_, _) => { foreach (var panel in _panels.Values) panel.Reset(); };
        row.Children.Add(Drop("settings", "Settings",
            Submenu("_Theme", "view.themeSystem", "view.themeLight", "view.themeDark"), reset));
        row.Children.Add(HelpButton = Drop("help", "Help (Alt+H)", Item("help.shortcuts"), new Separator(), Item("help.about")));
        return row;
    }

    public Button HelpButton { get; private set; } = null!;

    private static Button Drop(string icon, string tip, params Control[] entries)
    {
        var button = Icons.Button(icon, tip, () => { });
        var menu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedRight };
        foreach (var entry in entries) menu.Items.Add(entry);
        button.Flyout = menu;
        return button;
    }

    private Control ToolRow()
    {
        var row = new StackPanel
            { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 0), VerticalAlignment = VerticalAlignment.Center };
        (string Icon, string Command)[] buttons =
        [
            ("new", "file.new"), ("open", "file.open"), ("save", "file.save"), ("", ""), ("print", "file.print"), ("", ""),
            ("cut", "edit.cut"), ("copy", "edit.copy"), ("paste", "edit.paste"), ("crop", "image.crop"),
            ("deselect", "edit.deselect"), ("", ""), ("undo", "edit.undo"), ("redo", "edit.redo"), ("", ""),
        ];
        foreach (var (icon, id) in buttons)
        {
            if (icon == "")
            {
                row.Children.Add(ToolOptions.Bar());
                continue;
            }
            var button = Icons.Button(icon, Tip(id), () => Run(id));
            if (id is "image.crop" or "edit.deselect") _selectionControls.Add(button);
            if (id == "edit.undo") _undoControls.Add(button);
            if (id == "edit.redo") _redoControls.Add(button);
            row.Children.Add(button);
        }
        _gridToggle = new ToggleButton { Content = Icons.Create("grid"), Focusable = false };
        ToolTip.SetTip(_gridToggle, Tip("view.pixelGrid"));
        _gridToggle.Click += (_, _) => Run("view.pixelGrid");
        row.Children.Add(_gridToggle);
        _rulerToggle = new ToggleButton { Content = Icons.Create("rulers"), Focusable = false };
        ToolTip.SetTip(_rulerToggle, Tip("view.rulers"));
        _rulerToggle.Click += (_, _) => Run("view.rulers");
        row.Children.Add(_rulerToggle);
        return row;
    }

    private ToggleButton? _rulerToggle;
    private Ruler _across = null!, _down = null!;
    private Control _rulerCorner = null!;
    private Unit _unit;

    private Control WithRulers(Control canvas)
    {
        (_across, _down) = (new Ruler(Canvas, upright: false), new Ruler(Canvas, upright: true));
        _rulerCorner = new Border().Paint(Border.BackgroundProperty, "Chrome");
        Grid.SetColumn(_across, 1);
        Grid.SetRow(_down, 1);
        Grid.SetColumn(canvas, 1);
        Grid.SetRow(canvas, 1);
        RulersShown = false;
        return new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*"), ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            Children = { _rulerCorner, _across, _down, canvas },
        };
    }

    public bool RulersShown
    {
        get => _across.IsVisible;
        set => _across.IsVisible = _down.IsVisible = _rulerCorner.IsVisible = value;
    }

    /// <summary>What the rulers and the status bar measure in.</summary>
    public Unit Unit
    {
        get => _unit;
        set
        {
            _across.Unit = _down.Unit = _unit = value;
            _unitText.Text = value.Short();
            _position.Text = "";
        }
    }

    /// <summary>Menu icons with a frame around them while their setting is on.</summary>
    private readonly List<(string Command, Border Frame)> _marks = [];

    private Control Marked(string id, string icon)
    {
        if (id is not ("view.pixelGrid" or "view.rulers" or "view.pixels" or "view.inches" or "view.centimeters")) return Icons.Create(icon);
        var frame = new Border { Child = Icons.Create(icon), BorderThickness = new Thickness(1), Margin = new Thickness(-1) };
        _marks.Add((id, frame));
        return frame;
    }

    private void ShowMarks()
    {
        foreach (var (id, frame) in _marks)
        {
            var on = id switch
            {
                "view.pixelGrid" => Canvas.PixelGrid,
                "view.rulers" => RulersShown,
                "view.pixels" => Unit == Unit.Pixels,
                "view.inches" => Unit == Unit.Inches,
                _ => Unit == Unit.Centimeters,
            };
            frame.Background = on ? Palette.Brush(this, "Selected") : null;
            frame.BorderBrush = on ? Palette.Brush(this, "SelectedLine") : null;
            // A unit has no picture of its own, only the tick.
            frame.Child!.IsVisible = on || id is "view.pixelGrid" or "view.rulers";
        }
        if (_rulerToggle is not null) _rulerToggle.IsChecked = RulersShown;
    }

    private readonly TextBlock _unitText = new() { Text = "px", VerticalAlignment = VerticalAlignment.Center };

    private Button UnitButton()
    {
        var button = new Button
        {
            Classes = { "flat" }, Focusable = false, Margin = new Thickness(4, 0, 6, 0),
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 9,
                Children =
                {
                    _unitText,
                    new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M0,3L3,0L6,3Z"), VerticalAlignment = VerticalAlignment.Center }
                        .Paint(Avalonia.Controls.Shapes.Shape.FillProperty, "Ink"),
                },
            },
        };
        ToolTip.SetTip(button, "Units");
        var menu = new MenuFlyout { Placement = PlacementMode.Top };
        foreach (var id in new[] { "view.pixels", "view.inches", "view.centimeters" }) menu.Items.Add(Item(id));
        button.Flyout = menu;
        return button;
    }

    private string Tip(string id)
    {
        var command = _commands[id];
        var tip = MenuTitle(command).Replace("_", "").TrimEnd('.');
        return command.Keys.Length > 0 ? $"{tip} ({command.Keys[0]})" : tip;
    }

    private Control ImageList()
    {
        var all = Icons.Button("minus", "Image list", () => { }, 9);
        all.Content = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse("M0,0H7M0,3L3.5,6.5L7,3"), StrokeThickness = 1.2 }
            .Paint(Avalonia.Controls.Shapes.Shape.StrokeProperty, "Accent");
        all.Padding = new Thickness(5);
        all.VerticalAlignment = VerticalAlignment.Center;
        all.Click += (_, _) =>
        {
            var menu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedRight };
            foreach (var tab in _tabs)
            {
                var item = new MenuItem
                {
                    Header = ((tab.IsDirty ? "*" : "") + tab.Name).Replace("_", "__"),
                    Icon = new Image { Source = tab.Thumbnail(16) },
                };
                item.Click += (_, _) => Show(tab);
                menu.Items.Add(item);
            }
            menu.ShowAt(all);
        };
        DockPanel.SetDock(all, Dock.Right);
        var strip = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = _tabStrip, VerticalAlignment = VerticalAlignment.Bottom,
        };
        // The wheel moves along the pictures.
        strip.PointerWheelChanged += (_, e) =>
        {
            strip.Offset = strip.Offset.WithX(strip.Offset.X - 78 * (e.Delta.Y + e.Delta.X));
            e.Handled = true;
        };
        return new DockPanel
        {
            Margin = new Thickness(10, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Children = { all, strip },
        };
    }

    private Control ImageCard(ImageTab tab)
    {
        var close = Icons.Button("close", "Close", () => Act(() => CloseTab(tab)), 10);
        // Click bubbles, so without this the card would show the tab that was just closed.
        close.Click += (_, e) => e.Handled = true;
        (close.Padding, close.Opacity) = (new Thickness(2), 0);
        (close.HorizontalAlignment, close.VerticalAlignment) = (HorizontalAlignment.Right, VerticalAlignment.Top);
        close.Paint(Button.BackgroundProperty, "Field");

        var size = OwnTitle ? 76 : 52;
        var content = new Panel
        {
            Children =
            {
                new Image { Source = tab.Thumbnail(size - 8), MaxWidth = size - 8, MaxHeight = size - 8 },
                close,
            },
        };
        if (tab.IsDirty)
            content.Children.Add(new Avalonia.Controls.Shapes.Ellipse
            {
                Width = 9, Height = 9, Fill = Brush.Parse("#F2A33A"), Stroke = Brush.Parse("#9A5B0E"), StrokeThickness = 1,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(1),
            });
        var card = new Button
        {
            Classes = { "flat" }, Width = size, Height = size, Padding = default, Focusable = false, Content = content,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch,
            ContextMenu = TabMenu(tab),
        };
        card.Classes.Set("selected", tab == ActiveTab);
        card.PointerEntered += (_, _) => close.Opacity = 1;
        card.PointerExited += (_, _) => close.Opacity = 0;
        ToolTip.SetTip(card, (tab.IsDirty ? "*" : "") + (tab.Path ?? tab.Name));
        return card;
    }

    private Control StatusRow()
    {
        _zoomBox.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            if (double.TryParse(_zoomBox.Text?.TrimEnd('%', ' '), out var percent) && percent > 0)
                Canvas.ZoomTo(percent / 100);
            Canvas.Focus();
            e.Handled = true;
        };
        _zoomSlider.ValueChanged += (_, _) =>
        {
            if (!_syncing) Canvas.ZoomTo(FromSlider(_zoomSlider.Value));
        };

        static Control With(string icon, TextBlock text) => new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 2, Children = { Icons.Create(icon), text },
        };
        _angle.Margin = new Thickness(0, 0, 16, 0);
        _size.MinWidth = 94;
        _position.MinWidth = 86;
        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                _angle, With("size", _size), With("position", _position), UnitButton(), _zoomBox,
                Icons.Button("fit", Tip("view.zoomWindow"), () => Run("view.zoomWindow")),
                Icons.Button("zoom-out", Tip("view.zoomOut"), () => Run("view.zoomOut")), _zoomSlider,
                Icons.Button("zoom-in", Tip("view.zoomIn"), () => Run("view.zoomIn")),
            },
        };
        DockPanel.SetDock(right, Dock.Right);
        DockPanel.SetDock(_hintIcon, Dock.Left);
        _hint.TextTrimming = TextTrimming.CharacterEllipsis;
        return new Border { Height = 26, Child = new DockPanel { Children = { right, _hintIcon, _hint } } }
            .Paint(Border.BackgroundProperty, "Status");
    }

    // Wording and icons of the menus

    private static readonly Dictionary<string, string> MenuIcons = new()
    {
        ["file.new"] = "new", ["file.open"] = "open", ["file.save"] = "save",
        ["edit.undo"] = "undo", ["edit.redo"] = "redo", ["edit.cut"] = "cut", ["edit.copy"] = "copy",
        ["edit.paste"] = "paste", ["edit.erase"] = "eraser", ["edit.fill"] = "fill", ["edit.selectAll"] = "select-rectangle",
        ["edit.deselect"] = "deselect", ["view.zoomIn"] = "zoom-in", ["view.zoomOut"] = "zoom-out",
        ["view.zoomWindow"] = "fit", ["view.zoomSelection"] = "zoom-selection", ["view.actualSize"] = "actual-size",
        ["view.pixelGrid"] = "grid", ["view.rulers"] = "rulers", ["view.pixels"] = "check", ["view.inches"] = "check",
        ["view.centimeters"] = "check", ["file.print"] = "print", ["image.crop"] = "crop", ["image.flatten"] = "merge",
        ["layers.add"] = "add", ["layers.delete"] = "delete", ["layers.duplicate"] = "duplicate", ["layers.merge"] = "merge",
        ["layers.import"] = "open", ["layers.properties"] = "properties", ["help.shortcuts"] = "help",
    };

    private static readonly Dictionary<string, string> MenuNames = new()
    {
        ["file.close"] = "_Close", ["edit.copyMerged"] = "Copy _Merged", ["edit.pasteLayer"] = "Paste into New _Layer",
        ["edit.pasteImage"] = "Paste into New _Image", ["edit.copySelection"] = "Copy Selection",
        ["view.zoomWindow"] = "Zoom to _Window", ["view.zoomSelection"] = "Zoom to _Selection",
        ["image.crop"] = "_Crop to Selection", ["layers.import"] = "_Import From File...",
        ["layers.goTop"] = "Go to Top Layer", ["layers.goAbove"] = "Go to Layer Above",
        ["layers.goBelow"] = "Go to Layer Below", ["layers.goBottom"] = "Go to Bottom Layer",
        ["layers.visibility"] = "Toggle Layer _Visibility",
    };

    /// <summary>Menus write each word with a capital, the way Windows programs do.</summary>
    private static string MenuTitle(Command command)
    {
        return MenuNames.TryGetValue(command.Id, out var name) ? name : TitleCase(command.Title);
    }

    private static string TitleCase(string text)
    {
        var words = text.Replace("…", "...").Split(' ').Select(word =>
        {
            if (word is "and" or "to" or "from") return word;
            var at = word.StartsWith('_') ? 1 : 0;
            return word.Length > at ? word[..at] + char.ToUpperInvariant(word[at]) + word[(at + 1)..] : word;
        });
        return string.Join(' ', words);
    }
}
