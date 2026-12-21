# Coordinates and layout

Lengths in the element tree are in units. The `Space` pin of the renderer sets the origin and the unit:

| `Space` | Origin | 1 unit |
|---|---|---|
| `DIPTopLeft` (default) | top left | 100 DIP, the device independent pixels of Qt |
| `DIP` | center | 100 DIP |
| `Normalized` | center | half the height of the renderer (height from -1 to 1) |
| `PixelTopLeft` | top left | 100 device pixels |

y points down in all of them, as in Skia. The help patch `HowTo Choose a Space` shows the four. `QtTexture` and `QtRenderer` have the same pin, see [Coordinates in Stride](stride.md#coordinates).

## Layout

`Row` and `Column` (category `Qt.Elements.Layout`, like `Grid` and `Flow` below) lay out their children with spacing, padding and alignment. Fed with a spread of elements they lay out the whole spread (`HowTo Layout a Spread with Row and Column (Spectral)`).

<img src="images/layout.png" width="820" alt="Column with centered children, Row with bottom aligned children, nested Row and Column">

Help patches: [Layout](help-patches.md#layout).

### Grid and Flow

<img src="images/grid-flow.png" width="820" alt="Grid (Spectral) with twelve tiles in four columns, Flow (Spectral) with tags of different widths wrapped into centered lines; Debug on shows the spacing">

`Grid` places its children in cells, `Flow` places them side by side and wraps. Both have a Spectral variant with one spread input, like `Row` and `Column`, and the same rules for the children: only the size of a child counts, its Transform stays visual around its Anchor, a child of size 0 or with Enabled off takes no space, a child with Opacity 0 keeps it. The pins after `Input`, `Auto Size`, `Size`, `Transform` and `Anchor`:

| Pin | Grid | Flow |
|---|---|---|
| `Columns` | number of columns (default 3); 0: from `Rows` and the number of children | – |
| `Rows` | number of rows (default 0: as many as needed); with `Columns` 0 as well the children form one row | – |
| `Direction` | `Left To Right` fills row by row (default), `Top To Bottom` column by column | `Left To Right` fills lines and wraps at the width (default), `Top To Bottom` fills columns and wraps at the height |
| `Spacing` | `Vector2`: X gap between columns, Y gap between rows | one gap between children and between lines |
| `Padding` | on all sides | on all sides |
| `Horizontal Alignment` | of a child in its cell (default `Left`) | `Left To Right`: of each line in the width; `Top To Bottom`: of a child in its column |
| `Vertical Alignment` | of a child in its cell (default `Top`) | `Left To Right`: of a child in its line; `Top To Bottom`: of each column in the height |

A column of a grid is as wide as its widest child, a row as high as its highest one. `Auto Size` on (the default): a grid takes the size of its content plus padding; a flow takes the side it wraps at from `Size` (`Left To Right`: `Size.X`, `Top To Bottom`: `Size.Y`) and the other side from its content. Off: `Size` counts on both sides, also 0. Spacing and padding are lengths in units.

The alignment is computed in QtNative: the grid uses the cell alignment of Qt's `Grid`, the line alignment of the flow is a pass of QtNative after Qt has positioned the children (Qt's `Flow` has none).
