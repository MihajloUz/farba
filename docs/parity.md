# Parity list

What Paint.NET's public documentation describes, and where Palitra stands.
All wording here is ours. Source: https://mail.getpaint.net/doc/latest/
(mainly `KeyboardMouseCommands.html` and the menu, window and tool pages),
read 2026-12-22.

**M (milestone):** 1, 2, 3 as in the design. A `?` means the design does not
name the item; the number is a proposal for the coordinator to confirm.
`no` = proposed to leave out.

**Status:** `todo`, `partial`, `done`, `n/a`. As of `edba884` only the shared
contracts exist, so nothing is done.

`LMB`/`RMB`/`MMB` = left/right/middle mouse button.
`×2` = press the key twice, less than a second apart. Tools sharing a letter
cycle on repeated presses; `Shift`+letter cycles the other way.

## Tools

The Paintbrush is the tool selected at start-up.

| Tool | Key | M | Status |
|---|---|---|---|
| Rectangle Select | `S` (or `Shift+S` ×4) | 1 | todo |
| Lasso Select | `S` ×2 (or `Shift+S` ×3) | 1 | todo |
| Ellipse Select | `S` ×3 (or `Shift+S` ×2) | 1 | todo |
| Magic Wand | `S` ×4 (or `Shift+S`) | 1 | todo |
| Move Selected Pixels | `M` | 1 | todo |
| Move Selection | `M` ×2 (or `Shift+M`) | 1 | todo |
| Zoom | `Z` | 1 | todo |
| Pan | `H` | 1 | todo |
| Paint Bucket | `F` | 1 | todo |
| Gradient | `G` | 2 | todo |
| Paintbrush | `B` | 1 | todo |
| Eraser | `E` | 1 | todo |
| Pencil | `P` | 1 | todo |
| Color Picker | `K` | 1 | todo |
| Clone Stamp | `L` | 2 | todo |
| Recolor | `R` | 2 | todo |
| Text | `T` | 2 | todo |
| Line / Curve | `O` | 2 | todo |
| Shapes | `O` ×2 (or `Shift+O`) | 2 | todo |

## Menu commands and shortcuts

### File (`Alt+F`)

| Command | Shortcut | M | Status |
|---|---|---|---|
| New | `Ctrl+N` | 1 | todo |
| Open | `Ctrl+O` | 1 | todo |
| Open Recent (last 10, thumbnails, clear list) | `Alt+F`, `R` | 1? | todo |
| Acquire from scanner | `Alt+F`, `Q` | no | todo |
| Close image | `Ctrl+W`, `Ctrl+F4` | 1 | todo |
| Save | `Ctrl+S` | 1 | todo |
| Save As | `Ctrl+Shift+S` | 1 | todo |
| Save All | `Ctrl+Alt+S` | 1? | todo |
| Print | `Ctrl+P` | 3? | todo |
| Exit | `Alt+F4`, or `Alt+F` then `X` | 1 | todo |

### Edit (`Alt+E`)

| Command | Shortcut | M | Status |
|---|---|---|---|
| Undo | `Ctrl+Z` | 1 | todo |
| Redo | `Ctrl+Y` | 1 | todo |
| Cut | `Ctrl+X`, `Shift+Delete` | 1 | todo |
| Copy | `Ctrl+C`, `Ctrl+Insert` | 1 | todo |
| Copy Merged | `Ctrl+Shift+C` | 1 | todo |
| Paste | `Ctrl+V`, `Shift+Insert` | 1 | todo |
| Paste into New Layer | `Ctrl+Shift+V` | 1 | todo |
| Paste into New Image | `Ctrl+Alt+V` | 1 | todo |
| Copy Selection (outline only) | `Ctrl+Alt+Shift+C` | 1? | todo |
| Paste Selection (outline; submenu per combine mode) | `Ctrl+Alt+Shift+V` (replace) | 1? | todo |
| Erase Selection | `Delete` | 1 | todo |
| Fill Selection (primary color) | `Backspace` | 1 | todo |
| Invert Selection | `Ctrl+I` | 1 | todo |
| Select All | `Ctrl+A` | 1 | todo |
| Deselect | `Ctrl+D`, `Enter` | 1 | todo |

### View (`Alt+V`)

| Command | Shortcut | M | Status |
|---|---|---|---|
| Zoom In | `Ctrl++` | 1 | todo |
| Zoom Out | `Ctrl+-` | 1 | todo |
| Zoom to Window (again: back to previous zoom, centred) | `Ctrl+B` | 1 | todo |
| Zoom to Selection | `Ctrl+Shift+B` | 1 | todo |
| Actual Size | `Ctrl+0` | 1 | todo |
| Pixel Grid (only visible from 200 %) | none | 1? | todo |
| Rulers | none | 2? | todo |
| Units: pixels, inches, centimetres | none | 2? | todo |

### Image (`Alt+I`)

| Command | Shortcut | M | Status |
|---|---|---|---|
| Crop to Selection | `Ctrl+Shift+X` | 1 | todo |
| Resize (percent or size, keep ratio, DPI, resampling choice) | `Ctrl+R` | 1 | todo |
| Canvas Size (anchor, fill color) | `Ctrl+Shift+R` | 1 | todo |
| Flip Horizontal / Vertical (all layers) | none | 1 | todo |
| Rotate 90° clockwise | `Ctrl+H` | 1 | todo |
| Rotate 90° counter-clockwise | `Ctrl+G` | 1 | todo |
| Rotate 180° | `Ctrl+H` ×2 or `Ctrl+G` ×2 | 1 | todo |
| Color Profile (assign / convert) | none | 3? | todo |
| Flatten (needs 2+ layers) | `Ctrl+Shift+F` | 1 | todo |

### Layers (`Alt+L`)

| Command | Shortcut | M | Status |
|---|---|---|---|
| Add New Layer (above active, transparent) | `Ctrl+Shift+N` | 1 | todo |
| Delete Layer (never the last one) | `Ctrl+Shift+Delete` | 1 | todo |
| Duplicate Layer | `Ctrl+Shift+D` | 1 | todo |
| Merge Layer Down | `Ctrl+M` | 1 | todo |
| Toggle Layer Visibility | `Ctrl+,` | 1 | todo |
| Import From File as new layer(s), growing the canvas if needed | none | 1? | todo |
| Flip layer Horizontal / Vertical, Rotate 180° | none | 1? | todo |
| Rotate / Zoom layer (3 axes, pan, zoom, tiling) | `Ctrl+Shift+Z` | 2? | todo |
| Go to Top Layer | `Ctrl+Alt+PgUp` | 1 | todo |
| Go to Layer Above | `Alt+PgUp` | 1 | todo |
| Go to Layer Below | `Alt+PgDn` | 1 | todo |
| Go to Bottom Layer | `Ctrl+Alt+PgDn` | 1 | todo |
| Move Layer Up / Down / to Top / to Bottom | none (`Ctrl`+click the up/down button = top/bottom) | 1 | todo |
| Layer Properties (name, visible, blend mode, opacity) | `F4`, double-click layer | 1 | todo |

### Adjustments (`Alt+A`)

All act on the selection, or the whole active layer without one.

| Command | Shortcut | Controls | M | Status |
|---|---|---|---|---|
| Auto-Level | `Ctrl+Shift+L` | none | 2 | todo |
| Black and White | `Ctrl+Shift+G` | none | 2 | todo |
| Brightness / Contrast | `Ctrl+Shift+T` | two sliders | 2 | todo |
| Curves | `Ctrl+Shift+M` | luminosity or RGB graph | 2 | todo |
| Exposure | none | | 2? | todo |
| Highlights / Shadows | none | | 2? | todo |
| Hue / Saturation | `Ctrl+Shift+U` | hue, saturation, lightness | 2 | todo |
| Invert Alpha | `Ctrl+Alt+I` | none | 2? | todo |
| Invert Colors | `Ctrl+Shift+I` | none | 2 | todo |
| Levels | `Ctrl+L` | in/out points, gamma, per channel | 2 | todo |
| Posterize | `Ctrl+Shift+P` | 2–64 steps, channels linkable | 2 | todo |
| Sepia | `Ctrl+Shift+E` | intensity | 2 | todo |
| Temperature and Tint | none | | 2? | todo |

### Effects (`Alt+C`)

`Ctrl+F` repeats the last effect with the same settings.

| Submenu | Effects | M | Status |
|---|---|---|---|
| Artistic | Ink Sketch, Oil Painting, Pencil Sketch | 3 | todo |
| Blurs | Bokeh, Fragment, Gaussian, Median, Motion, Radial, Sketch, Square, Surface, Unfocus, Zoom | 3 | todo |
| Color | Quantize | 3 | todo |
| Distort | Bulge, Crystalize, Dents, Frosted Glass, Morphology, Pixelate, Polar Inversion, Tile Reflection, Twist | 3 | todo |
| Noise | Add Noise, Reduce Noise (Median is also mentioned here) | 3 | todo |
| Object | Drop Shadow | 3 | todo |
| Photo | Glow, Red Eye Removal, Sharpen, Soften Portrait, Straighten, Vignette | 3 | todo |
| Render | Clouds, Julia Fractal, Mandelbrot Fractal, Turbulence | 3 | todo |
| Stylize | Edge Detect, Emboss, Outline, Relief | 3 | todo |

### Settings, Help, other

| Command | Shortcut | M | Status |
|---|---|---|---|
| Settings (interface, canvas, tool defaults, tablet, graphics) | `Alt+X` | 2? | todo |
| Help menu | `Alt+H` | 1? | todo |
| Online documentation | `F1` | 3? | todo |
| Help search | `Ctrl+E` | no | todo |
| Open a given image from the command line | none | 1? | todo |
| Forced memory clean-up (diagnostic) | `Ctrl+Alt+Shift+~` | no | n/a |

## Keyboard and mouse on the canvas and window

| Action | Input | M | Status |
|---|---|---|---|
| Pan with any tool (not while typing text) | `Space`+LMB drag, or MMB drag | 1 | todo |
| Pan by keys / ten times faster | `Space`+arrows / `Ctrl+Space`+arrows | 1 | todo |
| Scroll up / down | wheel, `PgUp` / `PgDn` | 1 | todo |
| Scroll left / right | `Shift`+wheel or `Shift+PgUp`/`PgDn`, `Home` / `End` | 1 | todo |
| Jump to top-left / bottom-right | `Home` ×2 or `Shift+Home` / `End` ×2 or `Shift+End` | 1? | todo |
| Put top-left / bottom-right corner at screen centre | `Ctrl+Home` / `Ctrl+End` | 1? | todo |
| Zoom | `Ctrl`+wheel | 1 | todo |
| Nudge the current tool's object 1 px / 10 px | arrows / `Ctrl`+arrows | 1 | todo |
| Finish (commit) the live tool edit | `Enter`, `Esc`, `Ctrl+D`, Finish button | 1 | todo |
| Menu access keys | `Alt`, `Alt`+underlined letter | 1 | todo |
| Show/hide Tools, History, Layers, Colors | `F5`, `F6`, `F7`, `F8` | 1 | todo |
| Reset that panel's position and size | `Ctrl+Shift+F5`…`F8` | 1? | todo |
| Next / previous image | `Ctrl+Tab` or `Ctrl+PgDn` / `Ctrl+Shift+Tab` or `Ctrl+PgUp` | 1 | todo |
| Move image tab left / right | `Ctrl+Shift+PgUp` / `Ctrl+Shift+PgDn` | 1? | todo |
| Go to image number N | `Ctrl`+digit or `Alt`+digit | 1 | todo |
| Context menu of the current image tab | `Alt+-` | 1? | todo |
| Open tool drop-down | `Alt+T` | 1? | todo |
| Brush width −1 / +1 | `[` / `]` | 1 | todo |
| Brush width −5 / +5 | `Ctrl+[` / `Ctrl+]` | 1 | todo |
| Brush width presets | wheel over the box, or arrows inside it | 1? | todo |
| Swap primary and secondary colors | `X` | 1 | todo |
| Switch which color slot is active | `C` | 1 | todo |

The documentation writes "go to image number" as `X`; we read that as a
digit, since `Ctrl+X` and `Alt+X` are Cut and Settings.

## Tool behaviour

### Selection tools

| Behaviour | Input | M | Status |
|---|---|---|---|
| Replace the selection | drag | 1 | todo |
| Add | `Ctrl`+LMB | 1 | todo |
| Subtract | `Alt`+LMB | 1 | todo |
| Invert / "xor" (overlap is removed) | `Ctrl`+RMB | 1 | todo |
| Intersect | `Alt`+RMB | 1 | todo |
| Force square or circle | `Shift` while dragging | 1 | todo |
| Move the shape while still dragging it out | hold both mouse buttons | 1? | todo |
| Deselect | click outside the canvas, `Enter`, `Ctrl+D` | 1 | todo |
| Tool bar: combine mode | Replace, Add, Subtract, Intersect, Invert | 1 | todo |
| Tool bar: edge quality | antialiased or pixelated | 1? | todo |
| Rectangle only: any size, fixed ratio, fixed size | tool bar | 1? | todo |

- Lasso closes itself with a straight line back to the start.
- The outline is an animated dashed line; with a selection tool active the
  area is also tinted blue.
- Edits, adjustments and effects never reach outside an active selection.
- Selection changes appear as History entries.

### Magic Wand

| Behaviour | Input | M | Status |
|---|---|---|---|
| Combine modes | same modifiers as above, on click | 1 | todo |
| Global (all matching pixels) instead of contiguous | hold `Shift`; also a tool bar choice | 1 | todo |
| Tolerance slider, re-applied live to the last click | tool bar | 1 | todo |
| Drag the click point to re-apply | four-arrow handle | 1? | todo |
| Sample the layer or the whole image | tool bar | 1? | todo |
| Tolerance treats alpha premultiplied (default) or straight | tool bar | 1? | todo |

### Move tools

| Behaviour | Input | M | Status |
|---|---|---|---|
| Move | LMB drag inside, or far outside, the box | 1 | todo |
| Scale | drag a corner or edge handle (past the opposite one flips) | 1 | todo |
| Keep ratio / scale about centre / both | `Shift` / `Alt` / `Shift+Alt` + handle | 1 | todo |
| Rotate | drag just outside the box, or RMB anywhere | 1 | todo |
| Rotate in 15° steps (angle shown in status bar) | `Shift` | 1 | todo |
| Move the rotation centre | drag its marker | 1? | todo |
| Work on a copy (Move Selected Pixels) | `Ctrl` | 1 | todo |
| Resampling choice | tool bar | 1? | todo |

With no selection, Move Selected Pixels acts on the whole layer. Move
Selection changes the outline only.

### Zoom and Pan

| Behaviour | Input | M | Status |
|---|---|---|---|
| Zoom in / out | LMB / RMB click | 1 | todo |
| Zoom to a dragged rectangle | drag | 1 | todo |
| Pan tool drag | LMB or RMB; arrows while held | 1 | todo |

Zoom moves in fixed steps (…20, 25, 33, 50, 67, 100, 150, 200, 300, 400, 500,
600, 800, 1000, 1200, 1400, 1600, 2000, 2400, 2800, 3200, 4000, 4800, 5600,
6400 %). Panning past the image edge is allowed.

### Paint Bucket

| Behaviour | Input | M | Status |
|---|---|---|---|
| Fill with primary / secondary | LMB / RMB (keys: `Backspace` / `Shift+Backspace`) | 1 | todo |
| Flip contiguous ↔ global for one click | `Shift` | 1 | todo |
| Stays editable until Finish: tolerance, color, click point | tool bar, Colors panel, handle | 1? | todo |
| Sample layer or image; alpha mode; blend mode; fill pattern | tool bar | 1? | todo |

### Paintbrush, Pencil, Eraser

| Behaviour | Input | M | Status |
|---|---|---|---|
| Brush / Pencil: primary / secondary | LMB / RMB | 1 | todo |
| Eraser | either button | 1 | todo |
| Width (decimals allowed), hardness (ignored when aliased), antialias | tool bar | 1 | todo |
| Spacing (% of width), path smoothing (on by default) | tool bar | 1? | todo |
| Pen pressure changes size | tool bar toggle | 1? | todo |
| Square brush tip as well as round | tool bar | 1? | todo |
| Fill pattern (RMB swaps the two colors) | tool bar | 2? | todo |
| Tool blend mode, including Overwrite | tool bar | 1? | todo |

- Pencil draws 1 px lines and uses the color's alpha.
- Eraser strength is the alpha of primary (LMB) or secondary (RMB). A fully
  erased pixel becomes transparent black; a partly erased one keeps its color.

### Color Picker

| Behaviour | Input | M | Status |
|---|---|---|---|
| Set primary / secondary | LMB / RMB | 1 | todo |
| Sample the composite image instead of the layer | `Ctrl`, or tool bar | 1 | todo |
| Sample size 1, 3, 5, 11, 31, 51 px (averaged) | tool bar | 1? | todo |
| After click: stay, previous tool, or Pencil | tool bar | 1? | todo |

### Gradient (M2)

| Behaviour | Input | Status |
|---|---|---|
| Primary→secondary / reversed | LMB drag / RMB drag | todo |
| Adjust ends; swap colors; move whole gradient | drag nub; RMB a nub; four-arrow handle | todo |
| 15° steps | `Shift` | todo |
| Seven shapes: linear, reflected, diamond, radial, conical, two spirals | tool bar | todo |
| Color or transparency (alpha only) mode; repeat none / wrap / mirror | tool bar | todo |

### Clone Stamp and Recolor (M2)

| Behaviour | Input | Status |
|---|---|---|
| Set clone source | `Ctrl`+LMB | todo |
| Clone; offset stays locked until a new source is set | LMB / RMB drag (that color's alpha = opacity) | todo |
| Recolor: LMB puts primary over secondary, RMB the reverse | drag | todo |
| Recolor sampling: first clicked color, or the other slot's color | tool bar | todo |

### Text (M2)

| Behaviour | Input | Status |
|---|---|---|
| Commit | `Esc` or Finish | todo |
| Move before commit | four-arrow handle; arrows while holding it | todo |
| Font, size, bold, italic, underline, strikeout, align, rendering mode | tool bar | todo |

### Line / Curve and Shapes (M2)

Both stay editable until committed (`Enter`, Finish, clicking outside, or
starting a new one).

| Behaviour | Input | Status |
|---|---|---|
| Draw in primary / secondary | LMB / RMB drag | todo |
| Line: 15° steps / draw from the centre | `Shift` / `Alt` before release | todo |
| Line: start cap / dash style / end cap | `,` / `.` / `/` | todo |
| Line: straight, spline or Bézier with four nubs | tool bar | todo |
| Shape: next / previous shape | `A` / `Shift+A` | todo |
| Shape: keep ratio / resize about centre / both | `Shift` / `Alt` / `Shift+Alt` | todo |
| Move 1 px / 10 px | arrows / `Ctrl`+arrows | todo |
| Rotate (15° with `Shift`) | RMB drag; arrows while RMB held | todo |
| Rounded rectangle corner size, in steps of 5 | `Ctrl`+click the −/+ buttons | todo |
| Shape modes: outline, filled, both; 29 preset shapes | tool bar | todo |

## Windows and bars

| Item | Contents | M | Status |
|---|---|---|---|
| Tool bar, first row | New, Open, Save, Print, Cut, Copy, Paste, Crop, Deselect, Undo, Redo, Pixel Grid, Rulers | 1 | todo |
| Tool bar, second row | tool drop-down, then options of the active tool | 1 | todo |
| Image strip | live thumbnails, unsaved mark, close button, middle-click closes, drag to reorder, right-click: Copy Path, Open Folder, Save, Save As, Close | 1 | todo |
| Unsaved-changes prompt | Save, Don't Save, Cancel | 1 | todo |
| Status bar | tool hint, progress, image size, cursor position, units, zoom box, fit/100 % toggle, zoom slider | 1 | todo |
| Tools panel | icon per tool, tooltip shows its key | 1 | todo |
| History panel | click any entry to go there; undone entries greyed; a new edit drops them; Undo/Redo buttons | 1 | todo |
| Layers panel | click selects, drag reorders; buttons: add, delete, duplicate, merge, up, down, properties | 1 | todo |
| Colors panel | wheel, two slots, swap, reset to black/white, More: RGB, HSV, alpha, hex | 1 | todo |
| Palette | 96 colors (32 when small); add, save, load, reset; text files with one `aarrggbb` per line | 2? | todo |
| Menu bar right side | four panel toggles, Settings, Help | 1 | todo |

Color wheel: LMB sets the active slot, RMB the other. `Ctrl` changes hue only,
`Alt` saturation only, `Shift` snaps to 15° spokes, `Ctrl+Shift` snaps hue in
15° steps at the current saturation. Palette swatches: same LMB/RMB rule.

## Formats

| Format | M | Status |
|---|---|---|
| PNG, JPEG, BMP, WebP | 1 | todo |
| Native layered format (`.palitra`) | 1 | todo |
| `.pdn` | 3 | todo |
| GIF, TGA, TIFF, DDS, HEIC, AVIF, JPEG XL, JPEG XR | 3? | todo |

Save asks for format options (with a preview and file size) where the format
has any. A single-layer image defaults to PNG, a layered one to the native
format.

Layer blend modes: the 14 in `BlendMode`. Tools additionally offer Overwrite.

## Defaults and clipboard behaviour

- New image: 800×600 (or clipboard size), one white layer named "Background".
  Added layers are named "Layer N" and are transparent black.
- Paste puts pixels on the active layer, selects them, switches to Move
  Selected Pixels, lands inside the visible area, and offers to grow the
  canvas if the pasted image is larger.
- Paste into New Layer creates the layer above the active one and activates it.
- Cut leaves transparent **white** and deselects. Erase Selection leaves
  transparent **black** and deselects. Fill Selection keeps the selection.
- Copy with no selection copies the whole layer; Copy Merged takes all layers.
- Crop to a non-rectangular selection uses its bounding box and clears pixels
  outside the shape.
- Canvas Size fill: transparent, primary, secondary, white or black.

## Not yet covered by the shared contracts

For the coordinator; checked against `src/Palitra.Core` at `edba884`.

- `ITool` has no "finish" step. Live fill, move, line, shapes and text need
  one (`Cancel` alone cannot commit).
- `ToolContext` has no selection combine mode, flood mode, sampling source,
  tool blend mode, selection edge quality or spacing.
- `ToolInput` carries no click count and no key presses (arrows, `A`, `,`).
