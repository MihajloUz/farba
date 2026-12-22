using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Palitra.App;
using Palitra.Core;
using Xunit;

namespace Palitra.App.Tests;

public sealed class HeadlessApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<Palitra.App.App>()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

internal static class Ui
{
    private static readonly HeadlessUnitTestSession Session =
        HeadlessUnitTestSession.StartNew(typeof(HeadlessApp));

    public static Task Run(Action test) =>
        Session.Dispatch(test, TestContext.Current.CancellationToken);
}

internal sealed class Rig
{
    public FakeOps Ops { get; } = new();
    public FakeDialogs Dialogs { get; } = new();
    public FakeClipboard Clipboard { get; } = new();
    public MainWindow Window { get; }
    public List<string> Ran { get; } = [];

    public Rig(ITool? tool = null)
    {
        Ops.Tool = tool;
        Window = new MainWindow(Ops, Dialogs, Clipboard) { Width = 1200, Height = 800 };
        Window.CommandRan += Ran.Add;
        Window.Show();
    }

    /// <summary>Closes the window and lets the posted close prompt run.</summary>
    public void Close()
    {
        Window.Close();
        Dispatcher.UIThread.RunJobs();
    }

    public void Press(Key key, KeyModifiers modifiers = KeyModifiers.None) =>
        Window.KeyPress(key, (RawInputModifiers)modifiers, PhysicalKey.None, null);
}

internal sealed class FakeOps : IImageOps
{
    private readonly HashSet<Document> _dirty = [];
    public List<string> Calls { get; } = [];
    public Exception? LoadError { get; set; }
    public Exception? SaveError { get; set; }
    public ITool? Tool { get; set; }

    public void MakeDirty(Document d) => _dirty.Add(d);
    public bool IsDirty(Document d) => _dirty.Contains(d);
    public void Render(Document d, RectI area, Surface target) => Calls.Add($"Render {area.Width}x{area.Height}");
    public Document Load(string path) => LoadError is null ? new Document(4, 4) : throw LoadError;

    public void Save(Document d, string path)
    {
        if (SaveError is not null) throw SaveError;
        Calls.Add($"Save {path}");
        _dirty.Remove(d);
    }

    public void Apply(Document d, ImageOp op) => Calls.Add(op.ToString());
    public void Resize(Document d, int width, int height) => Calls.Add($"Resize {width}x{height}");
    public void CanvasSize(Document d, int width, int height) => Calls.Add($"CanvasSize {width}x{height}");
    public Surface Copy(Document d, bool merged)
    {
        Calls.Add($"Copy merged={merged}");
        return d.Layers[d.ActiveLayerIndex].Surface.Clone();
    }
    public void Paste(Document d, Surface pixels, bool newLayer) => Calls.Add($"Paste newLayer={newLayer}");
    public void Erase(Document d, Bgra replacement) => Calls.Add($"Erase {replacement.R},{replacement.A}");
    public void Fill(Document d, Bgra color) => Calls.Add($"Fill {color.R}");
    public void SetLayer(Document d, int index, LayerProperties properties) => Calls.Add($"SetLayer {properties.Name}");
    public void MoveLayer(Document d, int from, int to) => Calls.Add($"MoveLayer {from} {to}");
    public ITool? CreateTool(string id, ToolContext context) => Tool;
}

internal sealed class FakeDialogs : IDialogs
{
    public CloseChoice Choice { get; set; } = CloseChoice.Cancel;
    public string? OpenPath { get; set; }
    public string? SavePath { get; set; }
    public List<string> Errors { get; } = [];
    public int Prompts { get; private set; }

    public Task<CloseChoice> AskUnsaved(string name) { Prompts++; return Task.FromResult(Choice); }
    public Task<string?> PickOpen() => Task.FromResult(OpenPath);
    public Task<string?> PickSave(string suggestedName) => Task.FromResult(SavePath);
    public Task<(int Width, int Height)?> AskSize(string title, int width, int height) =>
        Task.FromResult<(int, int)?>(null);
    public Task<LayerProperties?> AskLayer(LayerProperties current) => Task.FromResult<LayerProperties?>(null);
    public Task ShowError(string message) { Errors.Add(message); return Task.CompletedTask; }
}

internal sealed class FakeClipboard : IImageClipboard
{
    public Surface? Content { get; set; }
    public Task Set(Surface pixels) { Content = pixels; return Task.CompletedTask; }
    public Task<Surface?> Get() => Task.FromResult(Content);
}
