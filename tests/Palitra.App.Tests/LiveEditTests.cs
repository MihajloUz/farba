using Avalonia.Threading;
using Palitra.Core;
using Xunit;

namespace Palitra.App.Tests;

public class LiveEditTests
{
    private sealed class LiveTool : ITool
    {
        public List<string> Events { get; } = [];
        public string Id => "brush";
        public bool HasLiveEdit { get; private set; } = true;
        public void PointerDown(ToolInput input) { }
        public void PointerMove(ToolInput input) { }
        public void PointerUp(ToolInput input) { }
        public void Cancel() { Events.Add("cancel"); HasLiveEdit = false; }
        public void Finish() { if (HasLiveEdit) Events.Add("finish"); HasLiveEdit = false; }
    }

    /// <summary>Commands that change neither the document nor the selection.</summary>
    private static readonly string[] Harmless =
    [
        "edit.copySelection", "colors.swap", "colors.switch", "brush.smaller", "brush.larger", "brush.smaller5", "brush.larger5",
        "view.zoomIn", "view.zoomOut", "view.zoomWindow", "view.zoomSelection", "view.actualSize", "view.pixelGrid",
        "view.rulers", "view.pixels", "view.inches", "view.centimeters",
        "view.themeSystem", "view.themeLight", "view.themeDark",
        "scroll.up", "scroll.down", "scroll.left", "scroll.right", "scroll.topLeft", "scroll.bottomRight",
        "scroll.centerTopLeft", "scroll.centerBottomRight",
        "panel.tools", "panel.history", "panel.layers", "panel.colors",
        "panel.tools.reset", "panel.history.reset", "panel.layers.reset", "panel.colors.reset",
        "scroll.home", "scroll.end", "tools.list", "tab.menu", "help.shortcuts", "help.about", "help.menu",
        "shape.next", "shape.previous", "line.startCap", "line.dash", "line.endCap",
    ];

    [Fact]
    public Task Every_command_finishes_a_live_edit_unless_it_is_listed_as_harmless() => Ui.Run(() =>
    {
        var ids = new Rig().Window.CommandIds.ToList();
        Assert.Empty(Harmless.Except(ids));
        var wrong = new List<string>();
        foreach (var id in ids)
        {
            var tool = new LiveTool();
            var rig = new Rig(tool);
            rig.Window.Run(id);
            Dispatcher.UIThread.RunJobs();
            string[] expected = Harmless.Contains(id) ? [] : id == "edit.undo" ? ["cancel"] : id == "edit.redo" ? [] : ["finish"];
            if (!expected.SequenceEqual(tool.Events)) wrong.Add($"{id}: {string.Join(',', tool.Events)}");
            rig.Drop();
        }
        Assert.Empty(wrong);
    });
}
