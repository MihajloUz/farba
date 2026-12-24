using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Palitra.Tools.Adjustments;
using Palitra.Tools.Effects;
using K = Avalonia.Input.Key;
using M = Avalonia.Input.KeyModifiers;

namespace Palitra.App;

/// <summary>The Adjustments and Effects menus, and printing.</summary>
public sealed partial class MainWindow
{
    /// <summary>The settings used last, which the next run of the same adjustment or effect starts with.</summary>
    private readonly Dictionary<string, AdjustmentParameters> _lastSettings = [];
    private (IEffect Effect, EffectParameters Settings)? _lastEffect;
    private MenuItem _repeat = null!;

    /// <summary>The settings window that is open, if any.</summary>
    public OperationWindow? OpenOperation { get; private set; }

    private static readonly Dictionary<string, (string Name, KeyGesture? Keys)> AdjustmentMenu = new()
    {
        ["auto-level"] = ("Auto-Level", G(K.L, M.Control | M.Shift)),
        ["black-and-white"] = ("Black and White", G(K.G, M.Control | M.Shift)),
        ["brightness-contrast"] = ("Brightness / Contrast", G(K.T, M.Control | M.Shift)),
        ["curves"] = ("Curves", G(K.M, M.Control | M.Shift)),
        ["exposure"] = ("Exposure", null),
        ["highlights-shadows"] = ("Highlights / Shadows", null),
        ["hue-saturation"] = ("Hue / Saturation", G(K.U, M.Control | M.Shift)),
        ["invert-alpha"] = ("Invert Alpha", G(K.I, M.Control | M.Alt)),
        ["invert-colors"] = ("Invert Colors", G(K.I, M.Control | M.Shift)),
        ["levels"] = ("Levels", G(K.L, M.Control)),
        ["posterize"] = ("Posterize", G(K.P, M.Control | M.Shift)),
        ["sepia"] = ("Sepia", G(K.E, M.Control | M.Shift)),
        ["temperature-tint"] = ("Temperature / Tint", null),
    };

    /// <summary>Submenus and names that differ from the ones the effects give themselves.</summary>
    private static readonly Dictionary<string, (string Menu, string Name)> EffectMenu = new()
    {
        ["pixelate"] = ("Distort", "Pixelate"), ["drop-shadow"] = ("Object", "Drop Shadow"),
    };

    private static string EffectName(IEffect effect) => EffectMenu.TryGetValue(effect.Id, out var given) ? given.Name : TitleCase(effect.Name);

    private static string OperationTitle(string name, IImageOperation operation) => operation.HasDialog ? name + "..." : name;

    private void BuildOperationCommands()
    {
        foreach (var adjustment in AdjustmentCatalog.All)
        {
            var (name, keys) = AdjustmentMenu.TryGetValue(adjustment.Id, out var given) ? given : (TitleCase(adjustment.Name), null);
            Edit("adjust." + adjustment.Id, OperationTitle(name, adjustment), () => Adjust(adjustment, name), keys is null ? [] : [keys]);
        }
        foreach (var effect in EffectCatalog.All)
            Edit("effect." + effect.Id, OperationTitle(EffectName(effect), effect), () => Apply(effect));
        Edit("effect.repeat", "Repeat last effect", Repeat, G(K.F, M.Control));
        Edit("file.print", "_Print...", Print, G(K.P, M.Control));
    }

    private MenuItem AdjustmentsMenu() => Submenu("_Adjustments", [.. AdjustmentCatalog.All.Select(a => "adjust." + a.Id)]);

    private MenuItem EffectsMenu()
    {
        var menu = new MenuItem { Header = "Effe_cts" };
        _repeat = Item("effect.repeat");
        _repeat.IsVisible = false;
        menu.Items.Add(_repeat);
        foreach (var group in EffectCatalog.All
                     .GroupBy(e => EffectMenu.TryGetValue(e.Id, out var given) ? given.Menu : e.Menu).OrderBy(g => g.Key))
            menu.Items.Add(Submenu(group.Key, [.. group.OrderBy(EffectName).Select(e => "effect." + e.Id)]));
        return menu;
    }

    private async Task Adjust(IAdjustment adjustment, string name)
    {
        using var session = new AdjustmentSession(ActiveDocument, adjustment);
        if (!adjustment.HasDialog)
        {
            session.Finish();
            return;
        }
        var start = _lastSettings.GetValueOrDefault(adjustment.Id, adjustment.Defaults);
        session.Parameters = start;
        var window = new OperationWindow(name, "adjust." + adjustment.Id, adjustment, start, session.Histogram, value =>
        {
            session.Parameters = value;
            Canvas.InvalidateVisual();
        });
        if (!await Ask(window)) return;
        _lastSettings[adjustment.Id] = window.Value;
        session.Finish();
    }

    private async Task Apply(IEffect effect)
    {
        using var session = new EffectSession(ActiveDocument, effect, Context.Primary);
        var start = _lastSettings.GetValueOrDefault(effect.Id, session.Defaults.Values);
        Exception? failure = null;
        OperationWindow? window = null;
        var latest = Task.CompletedTask;
        // Awaited in the background: the window stays usable, and a newer value replaces a render still running.
        async void Preview(AdjustmentParameters value)
        {
            try
            {
                await (latest = session.UpdateAsync(session.Defaults with { Values = (SliderValues)value }));
                Canvas.InvalidateVisual();
            }
            catch (Exception e)
            {
                failure = e;
                window?.Close(false);
            }
        }
        window = new OperationWindow(EffectName(effect), "effect." + effect.Id, effect, start, null, Preview);
        Preview(start);
        var keep = await Ask(window);
        if (failure is not null) throw failure;
        if (!keep || !await Settle(session, () => latest)) return;
        await session.FinishAsync();
        _lastSettings[effect.Id] = window.Value;
        Remember(effect, session.Parameters!);
    }

    /// <summary>
    /// Waits for the last render. One that takes a while gets a window with its progress and a
    /// Cancel button: a slow effect must never be a reason to kill the app. False when cancelled.
    /// </summary>
    private async Task<bool> Settle(EffectSession session, Func<Task> latest)
    {
        async Task All()
        {
            Task waited;
            do await (waited = latest());
            while (waited != latest());
        }
        _busy = true;
        try
        {
            var all = All();
            if (await Task.WhenAny(all, Task.Delay(300)) != all)
            {
                var window = SlowOperation = new ProgressWindow(() => session.Progress);
                var shown = window.ShowDialog<bool?>(this);
                if (await Task.WhenAny(all, shown) == shown) return false;
                window.Close(true);
                await shown;
            }
            await all;
            return true;
        }
        finally
        {
            (_busy, SlowOperation) = (false, null);
        }
    }

    /// <summary>The window of an effect that takes a while, if one is shown.</summary>
    public ProgressWindow? SlowOperation { get; private set; }

    private void Remember(IEffect effect, EffectParameters settings)
    {
        _lastEffect = (effect, settings);
        _repeat.Header = "Repeat " + EffectName(effect);
        _repeat.Icon = Icons.Create("effect." + effect.Id);
        _repeat.IsVisible = true;
    }

    private async Task Repeat()
    {
        if (_lastEffect is not { } last) return;
        using var session = new EffectSession(ActiveDocument, last.Effect, last.Settings.Color);
        var render = session.UpdateAsync(last.Settings);
        if (await Settle(session, () => render)) await session.FinishAsync();
    }

    /// <summary>Shows the settings. The document has an open edit meanwhile, so the main window takes no input.</summary>
    private async Task<bool> Ask(OperationWindow window)
    {
        (_busy, OpenOperation) = (true, window);
        try
        {
            return await window.ShowDialog<bool?>(this) == true;
        }
        finally
        {
            (_busy, OpenOperation) = (false, null);
        }
    }

    /// <summary>Hands the picture to the printing of the system.</summary>
    private async Task Print()
    {
        if (!await _dialogs.AskPrint(ActiveTab.Name)) return;
        Canvas.Refresh();
        ActiveTab.Compose();
        var file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"print-{Guid.NewGuid():N}.png");
        using (var picture = Bitmaps.FromSurface(ActiveTab.Composite)) picture.Save(file, new PngBitmapEncoderOptions());
        if (OperatingSystem.IsWindows())
        {
            // The print window of Windows reads the file later, so it stays in the temporary folder.
            Process.Start(new ProcessStartInfo(file) { Verb = "print", UseShellExecute = true });
            return;
        }
        try
        {
            using var lp = Process.Start(new ProcessStartInfo("lp", ["-o", "fit-to-page", file]) { RedirectStandardError = true })!;
            var error = await lp.StandardError.ReadToEndAsync();
            await lp.WaitForExitAsync();
            if (lp.ExitCode != 0) throw new InvalidOperationException($"The picture was not printed. {error.Trim()}");
        }
        catch (System.ComponentModel.Win32Exception)
        {
            throw new InvalidOperationException("This computer has no printing set up. Install CUPS and add a printer, then try again.");
        }
        finally
        {
            File.Delete(file);
        }
    }
}
