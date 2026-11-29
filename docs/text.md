# Text

`Text` (category `Qt.Elements`) draws one piece of plain text with one style: one font, one size, one color. Connect it to a `Renderer` or a `Group`. This page describes the pins that change how the text looks; later pins for formatted text are added here.

## The Text node

- `Size` is the box the text is aligned, wrapped and elided in; the position comes from `Transform` and `Anchor`.
- `Font Family`, `Font Size`, `Weight`, `Italic` and `Color` set the look. An empty `Font Family` is the system default.
- `Horizontal Alignment`, `Vertical Alignment`, `Wrap`, `Elide`, `Line Height`, `Letter Spacing` and `Autofit` lay the text out inside `Size`.
- `Measured Size` returns the size of the laid-out text of the last frame, `Scene Bounds` its place in the scene.
- The optional pin `Style` takes a `TextStyle` (see [Style](#style)).
- The common pins (`Opacity`, `Clip`, `Debug`, `Interaction`, `Effect`, `Enabled`) are the same as on `Rectangle`.

## Render type

The optional pin `Render Type` chooses how the glyphs are drawn. The text, its layout and its size do not change, only the quality at the edges and the cost of changing it.

| Value | Use it for | Notes |
|---|---|---|
| `DistanceField` (default) | most text, and text that is animated, scaled or moved | Smooth at every size and cheap to change. Very large text can round off sharp corners. |
| `Curve` | very large text, or small text that is scaled up a lot | Keeps sharp outlines and corners at any size. For static or rarely changing text only (see below). |
| `Native` | small text such as labels, and text that stays still | The system's own text drawing with its hinting, crisp at small sizes. Not made for animation or scaling. |

- `Curve` redraws every glyph each time the text changes (new text, size, weight or an animated font axis). On the arm64 notebook a changed frame costs about 26–35 µs per glyph, so beyond a few hundred glyphs it drops below 60 fps. `DistanceField` animates about 3,000 glyphs at 60 fps. For animated text or animated font axes use `DistanceField`.
- Leave the pin on `DistanceField` unless the edges of large text look soft (use `Curve`) or small text looks blurry (try `Native`).
- `Native` looks different between systems (Windows, Linux), because each draws with its own rules.

## Style

The optional pin `Style` gives the whole text one look made with the `TextStyle` node (category `Qt.Text`). `TextStyle` has the pins `Font Family`, `Font Size`, `Weight`, `Italic`, `Color`, `Line Height`, `Letter Spacing`, `Underline`, `Strikeout`, `Variable Axes` and `Features`. Every pin is optional.

- **Unset inherits.** A pin you do not connect on `TextStyle` leaves the value of the matching pin on `Text` untouched. Cascade: pins of `Text` < `Style`. `Underline` and `Strikeout` only exist on `TextStyle`.
- **Variable axes.** `Variable Axes` takes a spread of `FontAxis` (`Tag`, `Value`), for example `wght` 650 or `wdth` 87. An axis the font does not have is ignored. A `Weight` on `TextStyle` or `Text` and a `wght` axis both set the weight; give only one of them.
- **Features.** `Features` takes a spread of `FontFeature` (`Tag`, `Value`, default 1), for example `smcp` (small capitals), `tnum` (tabular numbers) or `ss01`. Value 0 switches a feature off, higher values pick an alternate. A feature the font does not have is ignored.
- **Whole lists.** A connected `Variable Axes` or `Features` replaces the list below it; lists are not merged per tag. An empty spread on the pin means "none", while an unconnected pin means "inherit".
- **Units.** `Font Size` and `Letter Spacing` are in units of the scene here (`0.12` = 12 DIP with `DIPTopLeft`). The same `TextStyle` also styles the text of widgets through `SetText`, where they are DIP (see [Styles](styles.md#text-of-a-widget)).
- **Tags.** A tag is four printable ASCII characters ("wght"); anything else is skipped.
- Animating one axis value changes only that value in QtNative, not the whole text style. To animate axes, keep `Render Type` on `DistanceField` (see above).
- `TextStyle`, `FontAxis` and `FontFeature` return the same value as in the last frame while their pins do not change, so a still style costs nothing.
