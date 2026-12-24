using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Palitra.App;

/// <summary>Gives a dialog the same title row as the main window: picture, title and a close button.</summary>
internal static class DialogFrame
{
    /// <summary>macOS keeps its own title bar.</summary>
    private static readonly bool OwnTitle = !OperatingSystem.IsMacOS();

    public static void Fill(Window dialog, Control body, string? icon = null)
    {
        if (!OwnTitle)
        {
            dialog.Content = body;
            return;
        }
        dialog.WindowDecorations = WindowDecorations.BorderOnly;
        var close = Icons.Button("exit", "Close", dialog.Close);
        close.Classes.Add("caption");
        (close.Width, close.Height) = (45, 29);
        DockPanel.SetDock(close, Dock.Right);
        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(8, 0) };
        if (icon is not null) title.Children.Add(Icons.Create(icon));
        title.Children.Add(new TextBlock { Text = dialog.Title, VerticalAlignment = VerticalAlignment.Center });
        var bar = new Border { Height = 30, Child = new DockPanel { Children = { close, title } } }
            .Paint(Border.BackgroundProperty, "TitleBar");
        bar.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(bar).Properties.IsLeftButtonPressed) dialog.BeginMoveDrag(e);
        };
        DockPanel.SetDock(bar, Dock.Top);
        dialog.Content = new Border
        {
            BorderThickness = new Thickness(1),
            Child = new DockPanel { Children = { bar, new Border { Child = body }.Paint(Border.BackgroundProperty, "Panel") } },
        }.Paint(Border.BorderBrushProperty, "FrameLine");
    }

    /// <summary>A name with a line running to the right edge, above a group of settings.</summary>
    public static Control Heading(string text)
    {
        var name = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(name, Dock.Left);
        return new DockPanel
        {
            Children = { name, new Border { Height = 1, Margin = new Thickness(6, 2, 0, 0) }.Paint(Border.BackgroundProperty, "Line") },
        };
    }

    public static Button Push(string text, Action click)
    {
        var button = new Button { Content = text, MinWidth = 76 };
        button.Click += (_, _) => click();
        return button;
    }
}
