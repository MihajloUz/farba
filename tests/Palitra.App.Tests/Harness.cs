using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Palitra.App;
using Palitra.Core;
using Palitra.IO;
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

    /// <summary>Waits for an async test to finish, and fails it if it takes too long.</summary>
    public static Task Run(Func<Task> test, TimeSpan? limit = null) =>
        Session.Dispatch(async () =>
        {
            await test();
            return true;
        }, TestContext.Current.CancellationToken).WaitAsync(limit ?? TimeSpan.FromMinutes(2));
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
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Closes the window and lets the posted close prompt run.</summary>
    public void Close()
    {
        Window.Close();
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Closes the window whatever is open or unsaved in it, so that its pictures leave the memory.</summary>
    public void Drop()
    {
        Window.OpenOperation?.Close(false);
        Dispatcher.UIThread.RunJobs();
        Dialogs.Choice = CloseChoice.Discard;
        Close();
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

    public string? ReadOnly { get; set; }
    public List<SaveOptions> Options { get; } = [];
    /// <summary>Set to hold a save open until the test completes it.</summary>
    public TaskCompletionSource? Gate { get; set; }

    public Func<Document> Loaded { get; set; } = () => new Document(4, 4);
    public Task<Document> Load(string path) =>
        LoadError is null ? Task.FromResult(Loaded()) : Task.FromException<Document>(LoadError);

    public Func<string, SaveResult> Result { get; set; } = _ => SaveResult.Complete;

    public async Task<SaveResult> Save(Document d, string path, SaveOptions options)
    {
        if (SaveError is not null) throw SaveError;
        if (path == ReadOnly) throw new UnauthorizedAccessException("The file is read-only.");
        if (Gate is not null) await Gate.Task;
        Saved.Add(path);
        Options.Add(options);
        var result = Result(path);
        if (result == SaveResult.Complete) d.MarkSaved();
        return result;
    }

    public ITool? CreateTool(string id, ToolContext context) => Tool ?? new IdleTool(id);
}

internal sealed class IdleTool(string id) : ITool
{
    public string Id => id;
    public void PointerDown(ToolInput input) { }
    public void PointerMove(ToolInput input) { }
    public void PointerUp(ToolInput input) { }
    public void Cancel() { }
}

internal sealed class FakeDialogs : IDialogs
{
    public CloseChoice Choice { get; set; } = CloseChoice.Cancel;
    public string? OpenPath { get; set; }
    public string? SavePath { get; set; }
    public List<string> Errors { get; } = [];
    public int Prompts { get; private set; }

    public Queue<CloseChoice> Choices { get; } = new();
    public List<string> Notes { get; } = [];
    public Task<CloseChoice> AskUnsaved(string name, string? note)
    {
        Prompts++;
        if (note is not null) Notes.Add(note);
        return Task.FromResult(Choices.Count > 0 ? Choices.Dequeue() : Choice);
    }
    public bool PrintAnswer { get; set; }
    public Task<bool> AskPrint(string name) => Task.FromResult(PrintAnswer);
    public GrowChoice Grow { get; set; } = GrowChoice.Keep;
    public int GrowPrompts { get; private set; }
    public Task<GrowChoice> AskGrow(int width, int height) { GrowPrompts++; return Task.FromResult(Grow); }
    public List<string> Folders { get; } = [];
    public Task OpenFolder(string path) { Folders.Add(path); return Task.CompletedTask; }
    public IReadOnlyList<(string What, string Keys)>? Listed { get; private set; }
    public Task ShowShortcuts(IReadOnlyList<(string What, string Keys)> rows) { Listed = rows; return Task.CompletedTask; }
    public List<string> Offers { get; } = [];
    public string? Accept { get; set; }
    public Task<string?> OfferKeeping(string message, IReadOnlyList<string> formats)
    {
        Offers.Add(message);
        return Task.FromResult(Accept);
    }
    public (int Width, int Height)? Size { get; set; }
    public Task<string?> PickOpen() => Task.FromResult(OpenPath);
    /// <summary>Answers for successive pickers; the last one repeats.</summary>
    public Queue<string?> SavePaths { get; } = new();
    public List<string> Suggested { get; } = [];
    public Task<string?> PickSave(string suggestedName)
    {
        Suggested.Add(suggestedName);
        return Task.FromResult(SavePaths.Count > 0 ? SavePaths.Dequeue() : SavePath);
    }
    public FlatChoice Flat { get; set; } = FlatChoice.Flatten;
    public int FlatPrompts { get; private set; }
    public List<string> QualityPrompts { get; } = [];
    public Task<FlatChoice> AskFlatten(string fileName) { FlatPrompts++; return Task.FromResult(Flat); }
    public Task<SaveOptions?> AskSaveOptions(string extension, SaveOptions current)
    {
        QualityPrompts.Add(extension);
        return Task.FromResult<SaveOptions?>(current with { Quality = 80 });
    }
    public Task<(int Width, int Height)?> AskSize(string title, int width, int height) => Task.FromResult(Size);
    public Task<(int Width, int Height, Resampling Mode)?> AskResize(int width, int height) =>
        Task.FromResult(Size is { } s ? (s.Width, s.Height, Resampling.Nearest) : ((int, int, Resampling)?)null);
    public Task<(int Width, int Height, Anchor Anchor, CanvasFill Fill)?> AskCanvas(int width, int height) =>
        Task.FromResult(Size is { } s ? (s.Width, s.Height, Anchor.TopLeft, CanvasFill.White) : ((int, int, Anchor, CanvasFill)?)null);
    public List<string> LayersAsked { get; } = [];
    public Task<LayerProperties?> AskLayer(LayerProperties current)
    {
        LayersAsked.Add(current.Name);
        return Task.FromResult<LayerProperties?>(null);
    }
    public Task ShowError(string message) { Errors.Add(message); return Task.CompletedTask; }
}

internal sealed class FakeClipboard : IImageClipboard
{
    public Surface? Content { get; set; }
    public string? Text { get; set; }
    public Task SetText(string text) { Text = text; return Task.CompletedTask; }
    public Task<string?> GetText() => Task.FromResult(Text);
    public Task Set(Surface pixels) { Content = pixels; return Task.CompletedTask; }
    public Task<Surface?> Get() => Task.FromResult(Content);
}
