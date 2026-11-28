# 05 – `TextStyleSheet`: styles per role (Issue #TBD)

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
