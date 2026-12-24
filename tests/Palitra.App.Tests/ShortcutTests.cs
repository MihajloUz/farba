using Avalonia.Input;
using Xunit;
using M = Avalonia.Input.KeyModifiers;

namespace Palitra.App.Tests;

// Source: https://mail.getpaint.net/doc/latest/KeyboardMouseCommands.html
public class ShortcutTests
{
    private const M C = M.Control, S = M.Shift, A = M.Alt;

    public static TheoryData<Key, M, string> Shortcuts => new()
    {
        { Key.N, C, "file.new" }, { Key.O, C, "file.open" }, { Key.S, C, "file.save" },
        { Key.S, C | S, "file.saveAs" }, { Key.S, C | A, "file.saveAll" },
        { Key.W, C, "file.close" }, { Key.F4, C, "file.close" },
        { Key.Z, C, "edit.undo" }, { Key.Y, C, "edit.redo" },
        { Key.X, C, "edit.cut" }, { Key.Delete, S, "edit.cut" },
        { Key.C, C, "edit.copy" }, { Key.Insert, C, "edit.copy" }, { Key.C, C | S, "edit.copyMerged" },
        { Key.V, C, "edit.paste" }, { Key.Insert, S, "edit.paste" },
        { Key.V, C | S, "edit.pasteLayer" }, { Key.V, C | A, "edit.pasteImage" },
        { Key.Delete, M.None, "edit.erase" }, { Key.Back, M.None, "edit.fill" },
        { Key.I, C, "edit.invertSelection" }, { Key.A, C, "edit.selectAll" },
        { Key.D, C, "edit.deselect" }, { Key.Enter, M.None, "edit.deselect" },
        { Key.OemPlus, C, "view.zoomIn" }, { Key.OemMinus, C, "view.zoomOut" },
        { Key.B, C, "view.zoomWindow" }, { Key.B, C | S, "view.zoomSelection" }, { Key.D0, C, "view.actualSize" },
        { Key.X, C | S, "image.crop" }, { Key.R, C, "image.resize" }, { Key.R, C | S, "image.canvasSize" },
        { Key.H, C, "image.rotateCw" }, { Key.G, C, "image.rotateCcw" }, { Key.F, C | S, "image.flatten" },
        { Key.N, C | S, "layers.add" }, { Key.Delete, C | S, "layers.delete" },
        { Key.D, C | S, "layers.duplicate" }, { Key.M, C, "layers.merge" },
        { Key.OemComma, C, "layers.visibility" }, { Key.F4, M.None, "layers.properties" },
        { Key.PageUp, C | A, "layers.goTop" }, { Key.PageUp, A, "layers.goAbove" },
        { Key.PageDown, A, "layers.goBelow" }, { Key.PageDown, C | A, "layers.goBottom" },
        { Key.F5, M.None, "panel.tools" }, { Key.F6, M.None, "panel.history" },
        { Key.F7, M.None, "panel.layers" }, { Key.F8, M.None, "panel.colors" },
        { Key.F5, C | S, "panel.tools.reset" }, { Key.F8, C | S, "panel.colors.reset" },
        { Key.X, M.None, "colors.swap" }, { Key.C, M.None, "colors.switch" },
        { Key.OemOpenBrackets, M.None, "brush.smaller" }, { Key.OemCloseBrackets, M.None, "brush.larger" },
        { Key.OemOpenBrackets, C, "brush.smaller5" }, { Key.OemCloseBrackets, C, "brush.larger5" },
        { Key.Tab, C, "tab.next" }, { Key.PageDown, C, "tab.next" },
        { Key.Tab, C | S, "tab.previous" }, { Key.PageUp, C, "tab.previous" },
        { Key.PageUp, C | S, "tab.moveLeft" }, { Key.PageDown, C | S, "tab.moveRight" },
        { Key.D1, C, "tab.goto1" }, { Key.D2, A, "tab.goto2" },
        { Key.PageUp, M.None, "scroll.up" }, { Key.PageDown, M.None, "scroll.down" },
        { Key.PageUp, S, "scroll.left" }, { Key.PageDown, S, "scroll.right" },
        { Key.Home, M.None, "scroll.home" }, { Key.End, M.None, "scroll.end" },
        { Key.Home, S, "scroll.topLeft" }, { Key.End, S, "scroll.bottomRight" },
        { Key.Home, C, "scroll.centerTopLeft" }, { Key.End, C, "scroll.centerBottomRight" },
        { Key.Back, S, "edit.fillSecondary" }, { Key.T, A, "tools.list" }, { Key.Escape, M.None, "tool.finish" },
        { Key.A, M.None, "shape.next" }, { Key.A, S, "shape.previous" },
        { Key.OemComma, M.None, "line.startCap" }, { Key.OemPeriod, M.None, "line.dash" },
        { Key.OemQuestion, M.None, "line.endCap" },
    };

    [Theory]
    [MemberData(nameof(Shortcuts))]
    public Task Shortcut_runs_its_command(Key key, M modifiers, string command) => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Press(key, modifiers);
        Assert.Equal([command], rig.Ran);
        rig.Drop();
    });

    public static TheoryData<Key, M, string[]> ToolKeys => new()
    {
        { Key.S, M.None, ["select-rectangle", "select-lasso", "select-ellipse", "magic-wand", "select-rectangle"] },
        { Key.S, S, ["magic-wand", "select-ellipse", "select-lasso", "select-rectangle"] },
        { Key.M, M.None, ["move-pixels", "move-selection", "move-pixels"] },
        { Key.B, M.None, ["brush"] }, { Key.E, M.None, ["eraser"] }, { Key.P, M.None, ["pencil"] },
        { Key.K, M.None, ["color-picker"] }, { Key.F, M.None, ["fill"] },
        { Key.M, S, ["move-selection", "move-pixels"] },
        { Key.Z, M.None, ["zoom"] }, { Key.H, M.None, ["pan"] },
        { Key.G, M.None, ["gradient"] }, { Key.L, M.None, ["clone-stamp"] }, { Key.R, M.None, ["recolor"] }, { Key.T, M.None, ["text"] },
        { Key.O, M.None, ["line", "shapes", "line"] }, { Key.O, S, ["shapes", "line"] },
    };

    [Theory]
    [MemberData(nameof(ToolKeys))]
    public Task Tool_key_picks_and_cycles_tools(Key key, M modifiers, string[] expected) => Ui.Run(() =>
    {
        var rig = new Rig();
        rig.Window.SelectTool("brush");
        if (key == Key.B) rig.Window.SelectTool("pencil");

        foreach (var tool in expected)
        {
            rig.Press(key, modifiers);
            Assert.Equal(tool, rig.Window.ToolId);
        }
    });
}
