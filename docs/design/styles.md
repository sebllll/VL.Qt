# Styles

The nodes that build, merge and read styles for interactive elements (widgets such as Button, Slider, Checkbox, TextField). The code is `src/VL.Qt/Styles/` (the style record and the static nodes) and `src/VL.Qt/Nodes/Style/` (the setter nodes); the user page is [../styles.md](../styles.md).

## Context
- A style is an immutable C# record. Every field is `Optional<T>`; "not set" means inherit from the parent. It holds a shared set (colours per state, font, radius, padding, border) plus sub-objects per control type. The font part is a `TextStyle` per state (see "One text type" below).
- Widgets and Group have a `Style` pin. A Group passes its style on, and a style on a child overrides only the fields it sets. Primitives (Rectangle, Text) have no style pin.
- Resolution (base style → groups → element) happens entirely in C# in the reconciler. QtNative only receives fully resolved values.
- Hand-patched widgets implement `IStylable` with `Build(Style resolved) → IElement`.

## Design
### Chain form
- Setter nodes form a chain: a `Style` input on top, a `Style` output below, as in Skia and ImGui. An empty input means an empty style; an unconnected pin means "not set". There is no style constructor, because a chain with an empty input does the same.
- `Merge (Style)` combines two finished styles, for example a preset and overrides coming from another branch.
- Presets `Dark` and `Light` are patched from setter nodes, so they can be opened and copied as templates. There is no `Default` preset.
- Getter ("split") nodes return resolved values: fields that are not set fall back to the base style, and there is no `Optional`.

### Generic nodes per component, not per control
- `Frame`, `Text`, `Indicator`, `Track` are generic setters. `Indicator` covers slider handle, checkbox tick and switch knob; `Track` covers slider groove and switch track.
- Colours live in a separate `Colors` setter (pins Frame, Border, Text, Indicator, Track, Track Fill); the component nodes set sizes and shape.
- For quick overrides directly on a widget there are single-field setters per component (for example `Radius`), in the Advanced category. The text has none: one field is set with a `TextStyle` that sets only that field.
- Components of different controls are set separately by assigning the style on the widget or on a group of its own.

### One text type
- The text of a widget is a `TextStyle`, the type of the `Style` pin of `Text` (category `Qt.Text`), one per state (`StateValues<TextStyle>`). `SetText` has the pins `Style` and `States`; there are no setters for single text fields.
- Reason: a second type for the same thing (`Font Family`, `Font Size`, `Font Weight` on the style, the same pins plus more on `TextStyle`) would double nodes, pins, docs and native code, and every field added to text (axes, features, italic, letter spacing, underline, strikeout) would have to be added twice. With one type a widget gets all of them for free. It replaced an earlier decision to keep the two apart (design spike of rich text, option b, see [../topics/rich-text.md](../topics/rich-text.md)).
- Merge is the rule of every other field: per state, field by field through `TextStyle.Merge`, set fields of the stronger style win. A field a state does not set comes from Normal, resolved in C# before the style is sent, so QtNative sees one complete `TextStyle` per state.
- Wire: the text goes as `SET_TEXT_STYLES` with slot = state index, not as `SET_STYLE` fields. The meaning of a slot depends on the element (`Text`: slot 0 is the `Style` pin; a widget: slots 0..4 are its states). Sizes are DIP for widgets with no unit conversion, units of the scene for `Text`; that is why the pins `Font Size` and `Letter Spacing` of `TextStyle` say "unit depends on the use".
- Reader `Text` returns the `TextStyle` of one state; the single readers (`FontFamily`, `FontSize`, `Weight`, `Color`) stay.

### States
- Every setter, including the single-field ones, has a `States` pin of a flags enum (Normal, Hovered, Pressed, Disabled, Checked, combinable with `|`, plus `All`). The default is `All`, so a value applies to every state unless refined, for example `SetColors (States = Hovered)`.
- Inheritance is strictly per field and state. There are no automatically derived hover or pressed colours: no magic, and a value set with `All` behaves predictably.
- When several states are active, a fixed precedence applies: Disabled > Pressed > Hovered > Checked > Normal. Using the graph order as precedence (CSS-like "later wins") was rejected: the record would have to store ordered lists and QML would evaluate them at runtime, and the order would be hard to read across inheritance and `Merge`. Chain order only decides overriding of the same field in the same state.
- Every getter has a `State` input for exactly one state (no `|`). The helper `ResolveState (IsHovered, IsPressed, IsDisabled, IsChecked) → State` applies the fixed precedence, so a hand-patched widget that knows its state (for example from the interaction nodes) follows the same rules as the built-in widgets.

### Naming and categories
- A setter is named after the component with `Set` in front (`SetFrame`, `SetText`, `SetIndicator`, `SetTrack`, `SetColors`); the getter takes the plain name (`Frame`, …), as a record property reads `Radius` and writes `SetRadius`. The five bundle setters and `Merge` are process nodes that cache their output.
- Categories per component: `Qt.Style.Frame.SetFrame` (setter), `Qt.Style.Frame.Frame` (getter), `Qt.Style.Frame.SetRadius` and `Qt.Style.Frame.Radius` (single setter/getter, Advanced). The same applies to `Text`, `Indicator`, `Track`.
- Single colour setters sit with their component (`Qt.Style.Frame.SetColor`, `Qt.Style.Frame.SetBorderColor`, `Qt.Style.Indicator.SetColor`, …). The collective `SetColors` and `Colors` sit directly in `Qt.Style`, as do `Merge`, `ResolveState`, `Dark` and `Light`.
- Rationale: everything about one component is found in one place in the node browser, and the category name disambiguates identically named fields (`Radius` on Frame and on Indicator). A component name never occurs twice.

## Consequences

- Every new component setter needs a `States` pin and a getter with a `State` input, and sits in the category of its component. A new text field is added once, to `TextStyle`, and reaches `Text` and every widget.
- A hand-patched widget gets the same state rules as the built-in ones through `IStylable` and `ResolveState`.

## Alternatives considered

- **Precedence by graph order (CSS-like "later wins"):** see "States" above.
- **Own text part in the widget style** (`TextStylePart`: colour, family, size, weight per state, as in 0.10.0): rejected for the doubled nodes, pins and native code described under "One text type".
- **A node per control** (`ButtonStyle`, `SliderStyle`, …): the generic components cover several controls with one node.

## Open questions

- A `ForControl` node (a partial style for one control type only), if the generic component split proves insufficient.

## Evidence

The behaviour is protected by the style unit tests (`src/VL.Qt.Tests/Styles/`) and the SmokeTest scenario `style` (`src/VL.Qt.SmokeTest/StyleTest.cs`).
