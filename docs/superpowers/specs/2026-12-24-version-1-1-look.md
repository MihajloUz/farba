# Version 1.1: the look of Paint.NET

The owner misses Paint.NET on Linux and wants Palitra's interface to match it as exactly as possible. This replaces the cream and dark red style of version 1.

Match: arrangement, sizes, spacing, colors, control types, wording of standard commands, behavior.
Our own: the name Palitra, the app icon, every icon drawing, all code. Icons use the same subject, colors and size as people expect (blue selection shapes, orange pencil, pink eraser), drawn from scratch. Never trace, copy or commit Paint.NET's images.

Reference pictures, for looking only: `.worktrees/reference/` (git-ignored). Sources:
- https://paint.net/doc/latest/MainWindow.html (light, 5.0)
- https://paint.net/doc/latest/index.html (dark, 5.1.3)
- https://paint.net/screenshots.html (dark, 4.3.12, shown at a higher display scale)

Sizes below are pixels at 100 % scale, measured on the light 1202 x 867 picture. Check them against the picture when in doubt.

## Window, top to bottom
1. Title: `name - Palitra version`, with `*` before the name when unsaved. The system draws the title bar.
2. Menu row, about 28 high: File, Edit, View, Image, Layers, Adjustments, Effects. No Help menu here.
3. Toolbar row, about 27 high: New, Open, Save | Print | Cut, Copy, Paste, Crop, Deselect | Undo, Redo | Grid, Rulers.
4. Tool options row, about 27 high: one row of flat controls, starting with `Tool:`, the tool's icon and an arrow. `Finish` with a check mark at the end of the settings, gray while there is nothing to finish.
5. Image list: thumbnails about 76 x 76 with no names, starting right of the menus and spanning the menu and toolbar rows. Active: light blue fill, blue border. Unsaved: a mark in the top left corner. An arrow at the end lists all images.
6. Far right of the menu row: toggles for Tools, History, Layers and Colors (blue frame when shown), then Settings and Help.
7. Canvas area, then a status bar about 26 high.

## Floating windows
Square corners, soft shadow, title text on the left, red close button with a white x at the top right. They become see-through when the pointer is elsewhere and they cover the picture. Default places, about 5 px from the edges:
- Tools, top left: 52 x 284, two columns of 24 px cells. Order, left then right: rectangle select, move pixels; lasso, move selection; ellipse select, zoom; magic wand, pan; fill, gradient; brush, eraser; pencil, color picker; clone stamp, recolor; text, line; shapes (wide, centered).
- History, top right: 177 x 345. Rows 19 high, each with the icon of its action. Undo and Redo at the bottom.
- Layers, bottom right: 170 x 315. Rows about 50 high: thumbnail, name, check box on the right. Bottom: add, delete, duplicate, merge down, move up, move down, properties.
- Colors, bottom left: 210 x 247. Overlapping primary and secondary squares, swap arrow, small black and white reset, `More >>`, wheel, add color, palette menu, palette strip with two rows. `<< Less` state is 388 x 298: a palette with more rows, RGB, hex, HSV and opacity, each with a gradient slider and a number box.

## Status bar
Left: active tool icon and help text. Right: image size with icon, pointer position with icon, unit, zoom percent, fit to window, zoom out, slider, zoom in. Progress in the middle.

## Tool options
Sizes: minus button, editable list, plus button. Hardness, spacing and tolerance: a bar filled in blue up to the value, percent written inside, minus and plus beside it. Antialiasing, blend mode and selection clipping: icon buttons with an arrow. `|` between groups.

## Colors
| Part | Light | Dark |
|---|---|---|
| Menu, toolbar, title rows | #FFFFFF | #202020 |
| Canvas area | #CFCFCF | #303030 |
| Floating window title and footer | #FFFFFF | #242424 |
| Floating window body | #F0F0F0 (tools, empty lists), #F9F9F9 where see-through | #2A2A2A |
| Selected row or tool | #BFDDF5 | #1B486C, take the border from the picture |
| Accent, filled bars | #0078D7 | #0078D7 |
| Close button | #C75050 | #C75050 |
| Status bar | #F1F1F1 | #202020 |
| Text | black | white |

Theme follows the system, with a choice in Settings. Interface font: the system's sans font at 9 pt (12 px); Segoe UI is not free to ship.

## Canvas
Animated selection outline and a light blue tint inside the selection. Thin border around the picture.

## Done when
A screenshot at 1202 x 867 in light, laid beside the reference, shows the same parts in the same places within a few pixels, and the same is true for dark. Every command and lost-work test of version 1 still passes.
