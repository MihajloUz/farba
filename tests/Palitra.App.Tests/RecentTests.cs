using Avalonia.Input;
using Avalonia.Threading;
using Xunit;

namespace Palitra.App.Tests;

public sealed class RecentFilesTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("palitra-recent").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void The_newest_file_comes_first_and_ten_are_kept()
    {
        var recent = new RecentFiles(_folder);
        for (var i = 1; i <= 12; i++) recent.Add($"/pictures/{i}.png");
        recent.Add("/pictures/5.png");

        Assert.Equal(10, recent.Paths.Count);
        Assert.Equal("/pictures/5.png", recent.Paths[0]);
        Assert.Equal("/pictures/12.png", recent.Paths[1]);
        Assert.Single(recent.Paths, p => p == "/pictures/5.png");
    }

    [Fact]
    public void The_list_survives_a_restart_and_can_be_cleared()
    {
        new RecentFiles(_folder).Add("/pictures/a.png");
        var again = new RecentFiles(_folder);
        Assert.Equal(["/pictures/a.png"], again.Paths);

        again.Clear();
        Assert.Empty(new RecentFiles(_folder).Paths);
    }

    [Fact]
    public void A_folder_that_cannot_be_written_does_not_stop_the_app()
    {
        var file = Path.Combine(_folder, "not-a-folder");
        File.WriteAllText(file, "");
        var recent = new RecentFiles(file);
        recent.Add("/pictures/a.png");
        Assert.Equal(["/pictures/a.png"], recent.Paths);
    }

    [Fact]
    public Task Opened_and_saved_files_are_listed_and_can_be_reopened() => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Dialogs.OpenPath = "/tmp/opened.png";
        rig.Press(Key.O, KeyModifiers.Control);
        rig.Dialogs.SavePath = "/tmp/saved.png";
        rig.Press(Key.S, KeyModifiers.Control | KeyModifiers.Shift);
        Assert.Equal(["/tmp/saved.png", "/tmp/opened.png"], rig.Window.Recent.Paths);

        var entries = rig.Window.RecentEntries;
        Assert.Equal(["saved.png", "opened.png"], entries.Take(2).Select(e => (string)e.Header!));
        var tabs = rig.Window.TabCount;
        entries[1].RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.MenuItem.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(tabs + 1, rig.Window.TabCount);
    });
}
