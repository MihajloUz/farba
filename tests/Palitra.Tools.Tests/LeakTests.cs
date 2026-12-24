using System.Runtime.CompilerServices;
using Palitra.Core;
using Palitra.Tools.Drawing;
using Palitra.Tools.Vector;
using SkiaSharp;
using Xunit;
using static Palitra.Tools.Tests.Canvas;

namespace Palitra.Tools.Tests;

/// <summary>A tool that lives as long as the window must not keep closed pictures alive.</summary>
public class LeakTests
{
    [Fact]
    public void The_clone_stamp_does_not_keep_a_closed_picture()
    {
        var (tool, context, closed) = SetSourceAndClose();

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(closed.TryGetTarget(out _));
        Assert.Null(tool.Overlay);
        tool.PointerDown(At(5, 5));
        tool.PointerUp(At(5, 5));
        Assert.Empty(context.Document.History.Entries);
    }

    // Kept out of the caller, so that no local of its frame still refers to the picture.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (CloneStampTool, ToolContext, WeakReference<Document>) SetSourceAndClose()
    {
        var context = new ToolContext(new Document(40, 40));
        var tool = new CloneStampTool(context);
        tool.PointerDown(At(10, 10, ctrl: true));
        tool.PointerUp(At(10, 10, ctrl: true));
        // A painted stroke too, so that nothing of it stays behind either.
        tool.PointerDown(At(20, 20));
        tool.PointerUp(At(20, 20));
        var closed = new WeakReference<Document>(context.Document);
        context.Document = new Document(40, 40);
        return (tool, context, closed);
    }

    [Fact]
    public void Every_text_tool_gets_the_same_object_for_a_face()
    {
        var first = new FontCache();
        var second = new FontCache();
        var style = SKFontStyle.Bold;

        var face = first.Chosen("", style);
        var other = first.Fallback('中', style);
        first.Chosen("another family", style);

        Assert.Same(face, first.Chosen("", style));
        Assert.Same(face, second.Chosen("", style));
        Assert.Same(other, second.Fallback('中', style));
    }
}
