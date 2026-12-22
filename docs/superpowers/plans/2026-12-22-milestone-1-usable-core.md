# Milestone 1: Usable Core Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans for the tasks assigned to you. Steps use checkbox syntax. Your coordinator is the session "Paint.net Linux clone".

**Goal:** A desktop editor that opens, layers, draws on, selects, undoes and saves images.

**Architecture:** UI-free libraries (Core, IO, Tools) under an Avalonia app. Tools change pixels only through a history transaction, so every edit is undoable. The app renders the composited document and forwards pointer input to the active tool.

**Tech Stack:** C#, net10.0, Avalonia 12.2.2, SkiaSharp (the version Avalonia.Skia resolves), xunit.v3 4.0.4

**Spec:** docs/superpowers/specs/2026-12-22-palitra-design.md

## Global Constraints
- Original name, icons, colors, visual style and wording. Never copy Paint.NET code, artwork or documentation text; never decompile it. Only behaviour and shortcuts are matched.
- Behaviour reference: https://mail.getpaint.net/doc/latest/KeyboardMouseCommands.html and sibling pages. Read them; do not rely on memory.
- Core has no UI or SkiaSharp dependency.
- Pixels are 32-bit BGRA with straight (not premultiplied) alpha.
- Every image change is undoable; history stores only changed regions.
- Test first in Core, IO and Tools. UI tasks need a real screenshot.
- Prose (app text, errors, comments, docs, commits, reports) follows the unslop skill: plain words, concrete facts, no filler or hype.
- Commits: no AI attribution, no `--no-verify`. One worktree and branch per agent. Only the coordinator merges to master.

## Review Focus
- Saving fails midway (full disk): the original file survives (Task 3).
- Damaged or mislabelled image: clear error, app stays open (Tasks 3, 6).
- Stroke leaves the canvas or selection: clipped, no crash (Task 4).
- Closing with unsaved changes: Save / Don't save / Cancel (Task 6).
- Undo during an unfinished stroke: cancels the stroke, history intact (Tasks 2, 4).

## Shared contracts (Task 1, namespace Palitra.Core)
Starting point only. `docs/contracts.md` and the code take precedence.
```csharp
readonly record struct Bgra(byte B, byte G, byte R, byte A);
readonly record struct RectI(int X, int Y, int Width, int Height); // Intersect, Union, IsEmpty
sealed class Surface { Surface(int width, int height); int Width, Height; Bgra this[int x, int y]; Span<Bgra> Row(int y); Surface Clone(); }
enum BlendMode { Normal, Multiply, Additive, ColorBurn, ColorDodge, Reflect, Glow, Overlay, Difference, Negation, Lighten, Darken, Screen, Xor }
sealed class Layer { string Name; bool Visible; byte Opacity; BlendMode BlendMode; Surface Surface; }
sealed class Selection { bool IsEmpty; RectI Bounds; byte Coverage(int x, int y); } // empty = whole canvas editable
sealed class Document { int Width, Height; IReadOnlyList<Layer> Layers; int ActiveLayerIndex; Selection Selection; History History; bool IsDirty; event Action<RectI>? Invalidated; }
interface IHistoryEntry { string Name; void Undo(Document d); void Redo(Document d); }
interface IEditTransaction : IDisposable { Surface Target; void Touch(RectI area); void Commit(); } // Dispose without Commit restores pixels
interface ITool { string Id; void PointerDown(ToolInput i); void PointerMove(ToolInput i); void PointerUp(ToolInput i); void Cancel(); }
readonly record struct ToolInput(double X, double Y, bool Secondary, bool Ctrl, bool Shift, bool Alt, float Pressure);
sealed class ToolContext { Document Document; Bgra Primary, Secondary; double BrushSize, Hardness; bool Antialias; int Tolerance; }
```
`Document.BeginEdit(string name) : IEditTransaction` edits the active layer.
`Compositor.Render(Document d, RectI area, Surface target) : void`

### Task 1: Solution and contracts (coordinator)
**Files:** `Palitra.slnx`, `src/Palitra.{Core,IO,Tools,App}/`, `tests/Palitra.{Core,IO,Tools,App}.Tests/`
- [x] Create projects and the contracts above, with one passing smoke test per test project.
- [x] `dotnet test` passes; commit; create one branch and worktree per agent.

### Task 2: Documents, history, compositing (paint-net-00)
**Files:** `src/Palitra.Core/`, `tests/Palitra.Core.Tests/`
**Produces:** working `Document`, `History.Undo/Redo/Entries`, `Compositor`, selections with Replace/Add/Subtract/Intersect/Invert, layer operations (add, delete, duplicate, merge down, move, properties), image operations (crop, resize, canvas size, rotate, flip).
- [ ] Failing tests: edit then undo restores exact pixels; redo reapplies; dispose without commit changes neither pixels nor history; new edit clears redo; 50% white over opaque black gives 127 or 128 per channel; hidden layers are skipped; the last layer cannot be deleted; each image operation undoes to its original size and pixels.
- [ ] Implement, pass, commit per feature.

### Task 3: File formats (paint-net-00)
**Files:** `src/Palitra.IO/`, `tests/Palitra.IO.Tests/`
**Produces:** `ImageFile.Load(string path) : Document`, `ImageFile.Save(Document d, string path, SaveOptions o)`; throws `ImageFormatException` with a readable message.
- [ ] Failing tests: PNG round trip is pixel-exact including alpha; native `.palitra` (zip with JSON manifest and PNG layers) keeps every layer property; a truncated file throws `ImageFormatException`; type is detected from content; a failed save leaves the old file byte-identical (write to a temporary file, then rename).
- [ ] Implement PNG, JPEG, BMP, WebP and `.palitra`; pass; commit.

### Task 4: Drawing tools (paint-net-88)
**Files:** `src/Palitra.Tools/Drawing/`, `tests/Palitra.Tools.Tests/`
**Consumes:** Task 1 contracts. Use a small in-memory transaction fake until Task 2 merges.
- [ ] Failing tests: fast strokes have no gaps; strokes clip to canvas and selection; right button uses the secondary color; eraser lowers alpha; `Cancel` restores pixels; fill respects tolerance in contiguous and global modes; picker reads the clicked color.
- [ ] Implement pencil, brush, eraser, fill, color picker; pass; commit each.

### Task 5: Selection and move tools (paint-net-88, after Task 2 merges)
**Files:** `src/Palitra.Tools/Selecting/`, matching tests
- [ ] Failing tests: rectangle, ellipse, lasso and wand select expected pixels; modifier keys add and subtract as documented; moving pixels then undoing restores the source; moving a selection changes no pixels.
- [ ] Implement, pass, commit.

### Task 6: Application shell (paint-net-f6)
**Files:** `src/Palitra.App/`, `tests/Palitra.App.Tests/`
**Consumes:** Task 1 contracts; stub data until Tasks 2 to 5 merge.
- [ ] Canvas with checkerboard, zoom to pointer and pan; redraw only invalidated areas.
- [ ] Menus, tool options, image tabs, status bar; Tools, History, Layers and Colors panels on F5 to F8; light and dark themes; original SVG icons.
- [ ] Open, save, clipboard, drag and drop, unsaved-changes prompt, error dialog for unreadable files.
- [ ] Headless tests: each shortcut runs its command; Cancel keeps the window open. Screenshot both themes on Hyprland; commit.

### Task 7: Verification (paint-net-92, continuous)
**Files:** `tests/`, `docs/parity.md`
- [ ] First: write `docs/parity.md`, listing each documented tool, command and shortcut with its milestone and status, in our own words.
- [ ] Review each branch before merge: run its tests, probe the Review Focus list, report findings by `file:line` to the author and coordinator.
- [ ] Benchmark a brush stroke on 4000x3000 with 5 layers; target under 16 ms per update.
- [ ] Final end-to-end: open, draw, select, undo, save, reopen, compare.
