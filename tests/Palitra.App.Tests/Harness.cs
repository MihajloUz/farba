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
    public FakeBackend Backend { get; } = new();
    public FakeDialogs Dialogs { get; } = new();
    public FakeClipboard Clipboard { get; } = new();
    public MainWindow Window { get; }
    public List<string> Ran { get; } = [];

    public Rig(ITool? tool = null)
    {
        Backend.Tool = tool;
        Window = new MainWindow(Backend, Dialogs, Clipboard) { Width = 1200, Height = 800 };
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

internal sealed class FakeBackend : IBackend
{
    public List<string> Saved { get; } = [];
    public Exception? LoadError { get; set; }
    public Exception? SaveError { get; set; }
    public ITool? Tool { get; set; }

    public Document Load(string path) => LoadError is null ? new Document(4, 4) : throw LoadError;

    public void Save(Document d, string path)
    {
        if (SaveError is not null) throw SaveError;
        Saved.Add(path);
        d.MarkSaved();
    }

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
    public Task<(int Width, int Height, Resampling Mode)?> AskResize(int width, int height) =>
        Task.FromResult<(int, int, Resampling)?>(null);
    public Task<(int Width, int Height, Anchor Anchor, CanvasFill Fill)?> AskCanvas(int width, int height) =>
        Task.FromResult<(int, int, Anchor, CanvasFill)?>(null);
    public Task<LayerProperties?> AskLayer(LayerProperties current) => Task.FromResult<LayerProperties?>(null);
    public Task ShowError(string message) { Errors.Add(message); return Task.CompletedTask; }
}

internal sealed class FakeClipboard : IImageClipboard
{
    public Surface? Content { get; set; }
    public Task Set(Surface pixels) { Content = pixels; return Task.CompletedTask; }
    public Task<Surface?> Get() => Task.FromResult(Content);
}
