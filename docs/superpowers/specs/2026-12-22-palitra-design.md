# Palitra: design

Working name; keep it in one constant so it can be changed.

## Intent
The owner misses Paint.NET on Linux and wants an open-source editor that
replicates its workflow as closely as possible, for picture editing and drawing.
Someone used to Paint.NET should feel at home without relearning anything.

## Goals
- Match layout, tool behaviour, menu structure and keyboard shortcuts.
- Run on Linux (first), Windows and macOS.
- Stay responsive while drawing on a 4000x3000 image with several layers.

## Non-goals
- Loading Paint.NET's Windows plugins.
- Cloud features, accounts, telemetry.

## Anti-goals
- Copying Paint.NET's name, logo, icons, artwork, help text or code. No
  decompiling. Behaviour is replicated from public documentation and use;
  icons and text are original.
- A feature-rich app that draws slowly or loses work.

## Approaches
1. **C# + Avalonia + SkiaSharp (chosen).** One codebase for all three systems;
   .NET SDK already installed. Trade-off: larger downloads than native code.
2. C++ + Qt. Mature and fast, but slower to build and easier to crash.
3. Web technology + Electron. Quick interface work, but heavy on memory and
   weaker for large images.

The owner left the technology to us. This is the coordinator's choice.

## What the user sees
- Menu bar, tool options bar, image tabs with thumbnails, central canvas with a
  checkerboard behind transparency, status bar with size, position and zoom.
- Four floating panels: Tools, History, Layers, Colors, toggled with F5 to F8.
- Light and dark themes.

## Milestones
1. **Usable core:** open/save PNG, JPEG, BMP, WebP; layered native format;
   layers (add, delete, duplicate, merge, reorder, opacity, visibility, blend
   modes); undo/redo history; zoom/pan; pencil, brush, eraser, fill, color
   picker; rectangle, ellipse, lasso and magic wand selections; move tools;
   clipboard; crop, resize, canvas size, rotate, flip.
2. **Full toolset:** gradient, text, line/curve, shapes, clone stamp, recolor;
   adjustments (auto-level, black and white, brightness/contrast, curves,
   hue/saturation, invert, levels, posterize, sepia); live previews.
3. **Effects and compatibility:** blurs, sharpen, noise, distort, stylize,
   render effects; opening `.pdn` files if feasible from public information;
   packages; own plugin system.

## Structure
- `Palitra.Core`: documents, layers, blending, selections, history. No UI.
- `Palitra.IO`: file formats.
- `Palitra.Tools`: tools, adjustments, effects, built on Core.
- `Palitra.App`: Avalonia interface.
- `tests/`: automated tests per library.

## Rules
- Every image change is undoable, and only changed regions are stored.
- Closing with unsaved work asks first; saves never leave a half-written file.
- Core, IO and Tools are written test-first. UI work needs a screenshot check.
- Each builder uses a separate worktree. Nothing merges without review.
- No AI attribution in commits. Never bypass git hooks.

## Team
- paint-net-00: Core and IO
- paint-net-f6: App and original icons
- paint-net-88: Tools
- paint-net-92: tests, review, performance and visual checks
- Coordinator: shared interfaces, task order, merging

## Left to the builders
Internal data structures, icon drawing, test layout. Exact shortcuts and default
values must be checked against public Paint.NET documentation, not memory.
License: MIT proposed; the owner confirms before public release.
