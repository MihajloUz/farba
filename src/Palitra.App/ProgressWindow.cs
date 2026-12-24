using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;

namespace Palitra.App;

/// <summary>Shows how far a slow effect is and lets it be cancelled.</summary>
public sealed class ProgressWindow : Window
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(100) };

    /// <param name="progress">From 0 to 1.</param>
    public ProgressWindow(Func<double> progress)
    {
        Title = "Rendering";
        SizeToContent = SizeToContent.WidthAndHeight;
        CanResize = ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var bar = new ProgressBar { Width = 260, Height = 14, Minimum = 0, Maximum = 1 };
        var cancel = DialogFrame.Push("Cancel", () => Close(false));
        (cancel.IsCancel, cancel.HorizontalAlignment) = (true, HorizontalAlignment.Right);
        DialogFrame.Fill(this, new StackPanel { Margin = new Thickness(14, 12), Spacing = 12, Children = { bar, cancel } });
        _timer.Tick += (_, _) => bar.Value = progress();
        _timer.Start();
        Closed += (_, _) => _timer.Stop();
    }
}
