# Shared contracts

Agreed names between Core, IO, Tools and App. Ask the coordinator before
changing one. `src/Palitra.Core/Tooling.cs` holds the tool types.

## Painting and repainting
- Call `IEditTransaction.Touch(area)` before writing to `area`. It keeps the old
  pixels the first time and raises `Document.Invalidated` every time. Repeated
  calls for the same area must be cheap.
- Disposing without `Commit` restores the pixels and invalidates the same areas.
- Documents are used from the UI thread. The app collects invalidated areas and
  renders on the next frame, never inside the event handler.
- `Compositor.Render(document, area, target)`: `target` is area-sized. Pixel
  `(area.X, area.Y)` goes to `target[0, 0]`. It throws `ArgumentException` if
  `target` is smaller than `area` or `area` leaves the document.

- Render only what is visible or invalidated. Compositing all of a 4000x3000
  image with 5 layers took about 350 ms in the first benchmark.
- Overlay picks multiply or screen from the lower pixel, the usual definition.
  Paint.NET's documentation can be read as using the upper one. Unconfirmed until
  someone compares it with the program.

## Document members (paint-net-00 builds these)
Every method here is one undo step, except `MarkSaved`, `Render` and the copies.
```csharp
Document(int width, int height, IEnumerable<Layer> layers)  // for loading; all layers same size
void MarkSaved()                                 // IsDirty becomes false; undoing past this point makes it true

void AddLayer()                                  // transparent, above the active layer, becomes active
void AddLayer(string name, Surface pixels, int x, int y)  // paste into new layer, import
void DeleteLayer(int index)                      // InvalidOperationException for the last layer
void DuplicateLayer(int index)
void MergeLayerDown(int index)
void MoveLayer(int from, int to)
void SetLayerProperties(int index, LayerProperties p)
void Flatten()
readonly record struct LayerProperties(string Name, bool Visible, byte Opacity, BlendMode BlendMode);

void CropToSelection()
void Resize(int width, int height, Resampling mode)       // Nearest, Bilinear, Bicubic
void ResizeCanvas(int width, int height, Anchor anchor, Bgra fill)  // nine positions, TopLeft..BottomRight
void Rotate(Rotation rotation)                   // Clockwise90, CounterClockwise90, Half
void Flip(FlipAxis axis)                         // Horizontal, Vertical; all layers
void FlipLayer(int index, FlipAxis axis)

void SelectAll()
void Deselect()
void InvertSelection()
void Select(SelectionMask mask, CombineMode mode)
sealed class SelectionMask { SelectionMask(int width, int height); byte this[int x, int y] { get; set; } }

Surface CopySelection(bool merged)               // selection bounds; whole canvas without a selection
void EraseSelection(Bgra replacement)            // also deselects
void FillSelection(Bgra color)
void Paste(Surface pixels, int x, int y)         // into the active layer, selects the pasted area
```

## Files (`Palitra.IO`)
```csharp
Document ImageFile.Load(string path)
SaveResult ImageFile.Save(Document document, string path, SaveOptions options)
enum SaveResult { Complete, LayersLost, TransparencyLost }
sealed record SaveOptions { int Quality = 95; bool Lossless = false; }
sealed class ImageFormatException : Exception
```
- `Load` judges the type by content: PNG, JPEG, BMP, WebP or `.palitra`. It
  applies a JPEG's camera orientation. The result is not dirty.
- `Save` picks the format from the extension (`.palitra`, `.png`, `.jpg`,
  `.jpeg`, `.bmp`, `.webp`). Every format except
  `.palitra` holds the flattened image, so the app asks before saving layers to
  one.
- `Save` calls `MarkSaved` only when it returns `Complete`. Otherwise the
  document stays dirty and the app says what the file does not hold.
  - `LayersLost`: a format other than `.palitra`, unless the document is a single
    visible layer at full opacity with Normal blending.
  - `TransparencyLost`: JPEG or BMP, and some pixel is not fully opaque, so it was
    put on white. When both apply, the result is `LayersLost`.
  - Compression loss in JPEG and WebP still counts as `Complete`.
- Every format refuses, with `ImageFormatException`, a size that `Load` would
  reject, and leaves the old file untouched.
- JPEG and BMP have no transparency: the image is blended over white. BMP is
  written as 24-bit.
- `Quality` is 1 to 100, for JPEG and lossy WebP. Other values throw
  `ArgumentOutOfRangeException` when set. `Lossless` applies to WebP; it drops the
  color of fully transparent pixels.
- A save that fails leaves the old file unchanged. A read-only file is not
  replaced: `Save` throws `UnauthorizedAccessException`.
- `ImageFormatException`: unreadable content, an unsupported extension, or an
  image too large for the format. Its message is meant for the user.
- Missing files, full disks and permissions stay `IOException` or
  `UnauthorizedAccessException`. The app catches those too.
- Limits: 65535 pixels per side, 250 megapixels per image, and 1000 layers or
  1000 megapixels across all layers in a `.palitra` file.
  `Save` and `Load` use the same check, so a file that saves also opens. Past a
  limit, `Save` throws `ImageFormatException` and writes nothing.

## Adjustments (`Palitra.Tools.Adjustments`)
```csharp
record AdjustmentSetting(string Id, string Label, double Minimum, double Maximum,
                         double Default, double Step, string? LinkGroup = null)
abstract record AdjustmentParameters
record SliderValues : AdjustmentParameters        // double this[string id]; SliderValues With(string id, double value)
record LevelsChannel(byte InputBlack, byte InputWhite, double Gamma, byte OutputBlack, byte OutputWhite)
record LevelsSettings(LevelsChannel Rgb, LevelsChannel Red, LevelsChannel Green, LevelsChannel Blue) : AdjustmentParameters
record CurvePoint(byte Input, byte Output)
enum CurvesMode { Luminosity, Rgb }
record CurvesSettings(CurvesMode Mode, IReadOnlyList<CurvePoint> Luminosity, IReadOnlyList<CurvePoint> Red,
                      IReadOnlyList<CurvePoint> Green, IReadOnlyList<CurvePoint> Blue) : AdjustmentParameters

delegate void RowTransform(ReadOnlySpan<Bgra> source, Span<Bgra> result)   // thread-safe
sealed class Histogram { int[] Red, Green, Blue, Luminosity }              // 256 counts each

interface IAdjustment { string Id; string Name; IReadOnlyList<AdjustmentSetting> Settings;
                        AdjustmentParameters Defaults; bool HasDialog;
                        RowTransform Prepare(AdjustmentParameters parameters, Histogram histogram) }
static class AdjustmentCatalog { IReadOnlyList<IAdjustment> All }           // menu order

sealed class AdjustmentSession : IDisposable {
  AdjustmentSession(Document document, IAdjustment adjustment)   // applies Defaults to the active layer
  AdjustmentParameters Parameters { get; set; }                  // reapplies from the original pixels
  Histogram Histogram { get; }                                   // selected visible pixels of the original
  bool IsActive { get; }
  void Finish()                                                  // one undo step, or none without a change
  void Cancel()                                                  // exact restore; so does Dispose before Finish
}
```
- A session is not an `ITool`. The app calls the active tool's `Finish` before
  creating one, keeps the dialog modal, and calls `Cancel` on Undo.
- The setter runs at once on the calling thread. The app sends only the latest
  slider value and does not queue the ones in between.
- If the document ends the edit from outside (undo, another `BeginEdit`), the
  session becomes inactive. The setter, `Finish` and `Cancel` then do nothing.
- A partial selection mixes original and result by coverage.
- Slider values are clamped to their range, and a missing or NaN value means the
  default. Passing another kind of parameters throws `ArgumentException`.
- Defaults change nothing, except posterize (16 steps) and sepia (100).

## Effects (`Palitra.Tools.Effects`)
```csharp
interface IImageOperation { string Id; string Name; IReadOnlyList<AdjustmentSetting> Settings;
                            AdjustmentParameters Defaults; bool HasDialog }   // also the base of IAdjustment
record EffectParameters(SliderValues Values, Bgra Color) : AdjustmentParameters
interface IEffect : IImageOperation { string Menu; void Render(EffectRender render, SliderValues values) }
sealed class EffectRender { Surface Source; RectI Area; Surface Result; Bgra Color; CancellationToken Cancel;
                            double Progress; void For<T>(int count, double share, Func<T> local, Action<int, T> body) }
static class EffectCatalog { IReadOnlyList<IEffect> All }   // in menu order; Menu names the submenu

sealed class EffectSession : IDisposable {
  EffectSession(Document document, IEffect effect, Bgra color)   // color: the primary color when the dialog opens
  EffectParameters Defaults { get; }                             // includes a new random "seed" if the effect has one
  EffectParameters? Parameters { get; }                          // last asked for, clamped
  double Progress { get; }                                       // 0 to 1, of the latest render
  bool IsActive { get; }
  Task UpdateAsync(EffectParameters parameters)                  // renders from the original pixels
  Task FinishAsync()                                             // one undo step, or none without a change
  void Cancel()                                                  // exact restore at once; so does Dispose
}
```
- The constructor changes no pixel. The app calls the active tool's `Finish`
  before it, then `UpdateAsync(Defaults)` to show the first preview.
- Call the session from the window's thread only and await it there. Rendering
  runs on other threads, on all cores but one; the layer is written after the
  await, on the calling thread.
- A newer `UpdateAsync` cancels the older render, whose task then completes
  without an error. The layer keeps the previous preview meanwhile.
- `Progress` has no event: read it on a timer while a task is running.
- `FinishAsync` waits for the latest render. `Cancel` during it works as at any
  other time.
- If the document ends the edit from outside (undo, another `BeginEdit`), the
  session becomes inactive, the render is cancelled and its result dropped.
  When a tab closes, the app disposes the session.
- An error inside an effect restores the layer, ends the session and is thrown
  by the awaited task.
- To repeat an effect, pass the stored `EffectParameters` (values, seed and
  color) to a new session.
- Reading beyond the canvas repeats the border pixel. Effects may read outside
  the selection and never write there. Colors are averaged with alpha multiplied
  in, and partial selections mix the same way.

Memory on a 4000x3000 layer, where one full-size picture is 48 MB:
- the session holds two, the original and the result (96 MB), and 12 MB of
  selection coverage;
- the document's unfinished edit holds one more (48 MB) from the first preview;
- Gaussian blur uses 96 MB more while it renders. Sharpen and glow, which are
  built on it, do the same;
- drop shadow uses 144 MB more (a silhouette of the layer, then the blur);
- outline uses up to 48 MB more. The other effects need no full-size buffer.

Only one render runs at a time. After `Cancel`, the buffers are released once
the worker has stopped.

## History
- `Entries` lists every step, oldest first. Those from `Position` on are undone.
- `CanUndo`, `CanRedo` and the `Changed` event drive the History panel.
- `Undo` during an unfinished edit only cancels that edit. A second `BeginEdit`
  also cancels the first. `Commit` after a cancel does nothing.
- After a commit or cancel, `Touch` and `Target` throw
  `InvalidOperationException`, so a stale tool cannot change pixels unseen.
  The app calls `ITool.Cancel` before `History.Undo` or any other command.
- `CanUndo` is also true while an edit is unfinished, and `Changed` fires when an
  edit begins or ends.
- A commit that touched nothing adds no entry.

## Tools (paint-net-88 builds these)
Each tool class takes a `ToolContext` in its constructor.
Ids: `pencil`, `brush`, `eraser`, `fill`, `color-picker`, `select-rectangle`,
`select-ellipse`, `select-lasso`, `magic-wand`, `move-pixels`, `move-selection`.

`ToolContext.ColorsChanged` and `SettingsChanged` fire on real changes only. A
tool with a live edit listens to them and reapplies the edit.

Tools blend with `Blending.Blend(bottom, top, mode, opacity)` from Core, the
same function the compositor uses.

Tolerance (fill, magic wand) is a percentage of the full channel range: two pixels
match when no channel differs by more than that, premultiplied by default.

Zoom and pan (`zoom`, `pan`) belong to the app because they never touch the document.

The app calls `Finish` on Enter, Esc, Ctrl+D, a tool change, saving, or starting
another command, and `Nudge` for arrow keys. Undo during a stroke or live edit
calls `Cancel`.

`ToolContext.MoveResampling` (`Nearest`, `Bilinear`, `Bicubic`; default
`Bilinear`) sets how the move tools resample. A live move reapplies when it
changes.

`ITool.Angle` is the live edit's clockwise rotation in degrees, or null when
there is nothing to show. The app puts it in the status bar.

`ITool.Overlay` gives the outline and drag handles in image pixels. The app reads
it after every call to the tool and after `SettingsChanged`, and draws it at a
fixed screen size. The tool does the hit testing, with a radius based on
`ToolContext.ImagePixelsPerScreenPixel`.

Selection tools show the shape being dragged through `Overlay` and call
`Document.Select` once, on pointer up: it takes about 64 ms on 4000x3000.

When a second button goes down or up during a drag, the app sends `PointerMove`
with the new `BothButtons` value. `PointerDown` and `PointerUp` belong to the
button that started the drag.

## Milestone 2 tools
Ids: `shapes`, `line`, `text`, `gradient`, `clone-stamp`, `recolor`.

- Shapes, line, text and gradient keep a live edit until `Finish`. Clone stamp
  and recolor commit one step per stroke, like the brush.
- The button that starts a drag gives the main color. `Outline` and `Filled` use
  it. `Both` uses it for the outline and the other color for the fill.
- The shortcuts `,` `.` `/` (start cap, dash, end cap) and `A` / `Shift+A` (next
  and previous shape) only change `ToolContext`; the app handles them.
- Clone stamp: a press with `Ctrl` sets the source. The offset from it to the next
  stroke then stays until a new source is set. `Overlay` has one `CloneSource` handle.
  The button color's alpha sets the opacity.
- Recolor: the left button paints the primary color, the right the secondary, over
  pixels within `Tolerance` of the sampled color. Their differences from it are kept. A fully
  transparent pixel, or any pixel when the sampled color is fully transparent, has no
  color to differ by and takes the new one; its alpha shifts like the rest.
- Arrow keys during a right drag reach the tool as `Nudge` and rotate.
- `ToolOverlay` adds `OpenOutline`, `Caret` and `Highlights`.

### Text
The text tool is an `ITextTool`. It owns the string, the caret and the
selection, and it measures and draws the glyphs (SkiaSharp, in Tools).

While `IsEditing`, the app:
- sends typed and pasted text to `TypeText`;
- sends arrows, Home, End, Backspace, Delete, Enter and Ctrl+A to `KeyPress`
  with the Ctrl and Shift state, and does not `Nudge`;
- runs no single-key tool shortcuts and no Space panning;
- treats Enter as a new line, not `Finish`. Esc still finishes;
- implements copy as reading `SelectedText`, and cut as that followed by
  `KeyPress(Delete)`.

`Undo` while editing text cancels the whole live edit, as with the other tools.

Known limits of the text tool in milestone 2. It does not shape text, which SkiaSharp.HarfBuzz
would likely fix in milestone 3:

- Emoji are drawn in one color.
- A joined emoji, such as a family, shows as its separate people. The caret and Delete still
  treat it as one character.
- Skin tones are left off.

## Milestones
Every `?` in `docs/parity.md` is confirmed at the proposed number. The three
`no` items stay out.
