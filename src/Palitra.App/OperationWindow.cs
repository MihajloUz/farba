using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using Palitra.Tools.Adjustments;

namespace Palitra.App;

/// <summary>What an editor in an <see cref="OperationWindow"/> has to offer.</summary>
internal interface IOperationEditor
{
    AdjustmentParameters Value { get; set; }
    event Action? Edited;
    /// <summary>Buttons at the bottom left, beside OK and Cancel.</summary>
    IEnumerable<Button> Buttons { get; }
}

/// <summary>The settings of an adjustment or effect, with the picture following every change.</summary>
public sealed class OperationWindow : Window
{
    private readonly IOperationEditor _editor;
    private readonly Action<AdjustmentParameters> _preview;
    private bool _waiting;

    public OperationWindow(string title, string icon, IImageOperation operation, AdjustmentParameters start,
        Histogram? histogram, Action<AdjustmentParameters> preview)
    {
        _preview = preview;
        Title = title;
        SizeToContent = SizeToContent.WidthAndHeight;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _editor = start switch
        {
            CurvesSettings => new CurvesEditor(),
            LevelsSettings => new LevelsEditor(histogram ?? new Histogram()),
            _ => new SliderEditor(operation),
        };
        _editor.Value = start;
        _editor.Edited += Later;

        var ok = DialogFrame.Push("OK", () => { Now(); Close(true); });
        ok.IsDefault = true;
        var cancel = DialogFrame.Push("Cancel", () => Close(false));
        cancel.IsCancel = true;
        var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        left.Children.AddRange(_editor.Buttons);
        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(40, 0, 0, 0), Children = { ok, cancel },
        };
        DockPanel.SetDock(left, Dock.Left);
        DockPanel.SetDock(right, Dock.Right);
        DialogFrame.Fill(this, new StackPanel
        {
            Margin = new Thickness(10, 8), Spacing = 8,
            Children =
            {
                (Control)_editor,
                new Border { Height = 1 }.Paint(Border.BackgroundProperty, "Line"),
                new DockPanel { LastChildFill = false, Children = { left, right } },
            },
        }, icon);
    }

    public AdjustmentParameters Value => _editor.Value;

    /// <summary>A drag reports faster than a large picture can follow, so only the last value counts.</summary>
    private void Later()
    {
        if (_waiting) return;
        _waiting = true;
        Dispatcher.UIThread.Post(Now, DispatcherPriority.Background);
    }

    private void Now()
    {
        if (!_waiting) return;
        _waiting = false;
        _preview(_editor.Value);
    }
}

/// <summary>A slider, a number and a reset button for each setting.</summary>
internal sealed class SliderEditor : StackPanel, IOperationEditor
{
    private readonly List<Action> _show = [];
    private SliderValues _values;
    private bool _showing;

    public SliderEditor(IImageOperation operation)
    {
        (Width, Spacing) = (330, 5);
        _values = (SliderValues)operation.Defaults;
        var links = operation.Settings.Where(s => s.LinkGroup is not null).ToList();
        var linked = links.Count > 1 ? new CheckBox { Content = "Linked", IsChecked = true } : null;

        foreach (var setting in operation.Settings)
        {
            if (setting.Id == "seed")
            {
                Children.Add(DialogFrame.Heading("Random Noise"));
                var again = DialogFrame.Push("Reseed", () =>
                    Set(setting, Random.Shared.Next((int)setting.Minimum, (int)setting.Maximum + 1)));
                again.HorizontalAlignment = HorizontalAlignment.Left;
                Children.Add(again);
                continue;
            }
            var places = setting.Step < 1 ? 2 : 0;
            var slider = new Slider
            {
                Minimum = setting.Minimum, Maximum = setting.Maximum, VerticalAlignment = VerticalAlignment.Center,
                SmallChange = setting.Step, LargeChange = (setting.Maximum - setting.Minimum) / 10,
            };
            var number = new NumericUpDown
            {
                Minimum = (decimal)setting.Minimum, Maximum = (decimal)setting.Maximum, Increment = (decimal)setting.Step,
                FormatString = "F" + places, Width = 72, Height = 23, Margin = new Thickness(8, 0, 4, 0), TextAlignment = Avalonia.Media.TextAlignment.Right,
            };
            var reset = Icons.Button("undo", "Reset", () => Set(setting, setting.Default), 14);
            slider.ValueChanged += (_, e) => Set(setting, Math.Round(e.NewValue, places));
            number.ValueChanged += (_, _) => { if (number.Value is { } typed) Set(setting, (double)typed); };
            _show.Add(() =>
            {
                slider.Value = _values[setting.Id];
                // Rewriting the text of a field in use would move the cursor.
                if (number.Value != (decimal)_values[setting.Id]) number.Value = (decimal)_values[setting.Id];
            });
            DockPanel.SetDock(reset, Dock.Right);
            DockPanel.SetDock(number, Dock.Right);
            Children.Add(DialogFrame.Heading(setting.Label));
            Children.Add(new DockPanel { Children = { reset, number, slider } });
        }
        if (linked is not null) Children.Add(linked);

        void Set(AdjustmentSetting setting, double value)
        {
            if (_showing || _values[setting.Id] == value) return;
            _values = _values.With(setting.Id, value);
            if (setting.LinkGroup is not null && linked?.IsChecked == true)
                foreach (var other in links.Where(l => l.LinkGroup == setting.LinkGroup))
                    _values = _values.With(other.Id, value);
            Show();
            Edited?.Invoke();
        }
    }

    public event Action? Edited;
    public IEnumerable<Button> Buttons => [];

    public AdjustmentParameters Value
    {
        get => _values;
        set
        {
            _values = (SliderValues)value;
            Show();
        }
    }

    private void Show()
    {
        _showing = true;
        foreach (var show in _show) show();
        _showing = false;
    }
}
