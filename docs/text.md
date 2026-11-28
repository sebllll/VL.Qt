# Text

`Text` (category `Qt.Elements`) draws one piece of plain text with one style: one font, one size, one color. Connect it to a `Renderer` or a `Group`. This page describes the pins that change how the text looks; later pins for formatted text are added here.

## The Text node

- `Size` is the box the text is aligned, wrapped and elided in; the position comes from `Transform` and `Anchor`.
- `Font Family`, `Font Size`, `Weight`, `Italic` and `Color` set the look. An empty `Font Family` is the system default.
- `Horizontal Alignment`, `Vertical Alignment`, `Wrap`, `Elide`, `Line Height`, `Letter Spacing` and `Autofit` lay the text out inside `Size`.
- `Measured Size` returns the size of the laid-out text of the last frame, `Scene Bounds` its place in the scene.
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
