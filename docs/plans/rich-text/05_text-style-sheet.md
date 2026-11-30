# 05 – `TextStyleSheet`: styles per role (Issue #458)

## Goal

The look of `<strong>`, `<em>`, headings, code, links, quotes and list items is set in the patch, with good defaults per role.

## Context

Builds on the `RICH_TEXT` element of 04 and the style table of 03 (slots 1.. = roles). Overview: [00_overview.md](00_overview.md).

## Dependencies

- needs: 04 (`RichTextItem`, `applyStyleSlot`)  · blocks: 06 (`TextRole`, role slots)

## Files

- new: `src/VL.Qt/Text/TextStyleSheet.cs`, `src/VL.Qt/Text/TextRole.cs` (enum), `src/VL.Qt/Nodes/Text/TextStyleSheetNode.cs`
- change: `src/VL.Qt/Nodes/Elements/TextNode.cs` (`Text Style Sheet` pin)
- change: `src/VL.Qt.Native/elements/rich_text_item.cpp` (role detection + apply)
- change: `docs/text.md`
- new: `help/Qt/HowTo Style HTML Roles.vl`, line in `help/Help.xml`

## Role detection

After `setHtml`, roles are found in the parsed formats: `QTextBlockFormat::headingLevel` (H1–H6), `isAnchor` (Link), `fontFixedPitch` (Code), `textList` (ListItem), block indent/margins of `<blockquote>` (Quote), weight/italic of `<b>/<strong>`, `<i>/<em>` (Strong, Emphasis). Task 1 checks these rules against a test HTML; where a rule cannot tell a tag from an inline `style=""` (bold by tag vs. by CSS), a small pre-pass marks the tag before parsing.

**Decided (task 1):** the pre-pass is Qt's own CSS engine, not our own HTML parsing. The parsed formats cannot tell `<b>` from `font-weight:bold` or `<blockquote>` from a margin, and a role style laid over the formats afterwards could not let `style=""` win. So QtNative writes the role styles as the document's default style sheet with the tags of each role as selectors (`b, strong {…}`, `i, em`, `h1`…`h6`, `code, pre, tt`, `a[href]`, `blockquote`, `li`). Qt's importer applies it above the tag defaults and below `style=""`, field by field and through nested tags: the cascade and "an unset field keeps Qt's look" come from Qt, the styles survive a new text, and a role's font size is an explicit size that Autofit scales. Qt's CSS has no axes and no features: these are laid over the role's ranges after the parse, found from the formats where they are unambiguous (heading level, list, anchor href) and, for Strong, Emphasis, Code and Quote, from a probe parse with a word-spacing marker on the role's tags (only when such a role sets axes or features). Limits: a role that sets Underline or Strikeout decides both (one CSS property; the unset one is the tag's, a link stays underlined); a `style=""` with a word spacing on such a tag hides it from the axes; line height applies to block roles only. Slot = `(int)TextRole` (protocol.h `vlqt_text_role`); the wire layout is unchanged; the `vlqt_text_role` enum and the test export `vlqt_test_rich_text_format` bump the ABI to 34.

## Interfaces

- `enum TextRole { None, Strong, Emphasis, H1, H2, H3, H4, H5, H6, Code, Link, Quote, ListItem }` (06 uses it on `Span`).
- `TextStyleSheet` pins: Strong, Emphasis, H1 … H6, Code, Link, Quote, ListItem, each an optional `TextStyle`.
- Cascade: element pins < `Style` < role style < inline `style=""`.

## Acceptance

- [ ] Each role restyled in a SmokeTest image
- [ ] Inline `style=""` wins over the role style
- [ ] An unset role pin keeps the default
- [ ] Help patch (`manual-check`), docs, snapshot

## Task cut

1. Spike: role detection rules + pre-pass decision (Opus) – files: `rich_text_item.cpp`, test HTML in the SmokeTest.
2. C# types + node + defaults (Sonnet) – files: `Text/TextStyleSheet.cs`, `TextRole.cs`, node, `TextNode.cs`.
3. Native apply (Sonnet) – files: `rich_text_item.cpp`.
4. Tests, docs, help patch (Sonnet).

## Verification

Gate of `AGENTS.md` (see overview); SmokeTest reference images per role; a person checks the help patch (`manual-check`).
