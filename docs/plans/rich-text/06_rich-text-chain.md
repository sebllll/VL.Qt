# 06 – `RichText` chain and the `Rich Text` pin (Issue #459)

## Goal

Text is patched as spans with their own style, role and link, without HTML, and variable-font axes animate per span.

## Context

Uses the `RICH_TEXT` element (04), the style table and writer (03) and `TextRole` (05). The performance limit comes from the verdict of 01 (`docs/research/rich-text-axes.md`). Wire op `SET_RICH_TEXT` in [00_overview.md](00_overview.md).

## Dependencies

- needs: 04, 05; informed by 01  · blocks: 07, 08

## Files

- new: `src/VL.Qt/Text/RichText.cs` (immutable list of runs)
- new: nodes `Span`, `Paragraph`, `LineBreak` under `src/VL.Qt/Nodes/Text/`
- change: `src/VL.Qt/Nodes/Elements/TextNode.cs` (`Rich Text` pin wins over `Text` and `Format`)
- new: writer for `VLQT_OP_SET_RICH_TEXT = 20`; change `protocol.h` + C# mirror
- change: `src/VL.Qt.Native/elements/rich_text_item.cpp` (build the document from runs, keep cursor ranges per style slot)
- change: `docs/text.md`
- new: `help/Qt/HowTo Build Rich Text.vl`, line in `help/Help.xml`

## Interfaces

- `Span(Input, Text, Style, Role, Link)`; `Role` default none, `Link` set → role `Link` unless `Role` is set. `Paragraph(Input, Style)`, `LineBreak(Input)`.
- `SET_RICH_TEXT`: u32 id, u32 runCount; runs of kind span|paragraph|break, each with UTF-8 text, u16 style slot, u16 role, link UTF-8.
- The run list is rebuilt only when an input changes; a style change sends one slot (03's writer).

**Decided (tasks 1 and 3):** the wire and the native apply are described in [protocol.md](../../contributing/protocol.md#rich-text-runs). In short:

- `RichText` (`src/VL.Qt/Text/RichText.cs`) is a linked chain (append = one allocation, equality walks only up to the shared start, no allocation). Equality: kind, text, role, link, and the style **by identity** (a `TextStyle` node returns the same style while its pins do not change). Value equality would let two equal chains carry different slot numbers, so the next diff would compare against slots QtNative does not have.
- Span slots: one slot per distinct `TextStyle` instance, from 13 (`VLQT_TEXT_STYLE_FIRST_SPAN_SLOT`) in the order of first use. Grouping by value was rejected: an animated span whose value meets another span's value would merge and split slots, and each split sends the runs again and rebuilds the document.
- Internal API for tasks 2 and 4: `RichText.Empty.AddSpan(text, style, role, link)`, `AddParagraph(style, role)`, `AddLineBreak()`; `RichTextWriter.Runs(sink, id, last, cur)` before the style table, `RichTextWriter.Slots(ref styles, last, cur, mapping, rescale)` in it (after slot 0 and the roles), then `styles.End()`.
- Native cascade per span: pins < `Style` < paragraph role < paragraph style < span role < span style. A role's look comes from a parse of its tag alone with the role style sheet, so roles look the same in Html and in runs. A Paragraph run also takes a role (H1..H6, Quote, ListItem, Code give the block format) for `FromHtml` (08); the `Paragraph` node may leave it out.
- Measured on arm64 (`RichTextChainPerf`, Bahnschrift `wght`, frame work = apply + Qt work, background load): 3,000 animated glyphs 6.6 ms (NoWrap) / 11.8 ms (WordWrap); 6,000 animated 13.4 ms (NoWrap); 13,000 glyphs with 650 animated 5.5 ms (NoWrap) but 39.6 ms (WordWrap). With wrapping, every change measured the natural width with two layouts of the whole document; it is now measured per changed block (task `dkdr`): 3,000 animated 4.9 ms and 13,000 / 650 animated 4.2 ms with WordWrap (NoWrap 3.8 / 3.4 ms in the same run).

## Acceptance

- [ ] Chain equality is structural, so an unchanged chain sends nothing
- [ ] Animating one span's `wght` re-applies one char format (counter in the perf overlay or a SmokeTest hook)
- [ ] Performance within the verdict of 01
- [ ] Help patch (`manual-check`), docs, snapshot

## Task cut

1. Interface: `RichText` type, run wire format (Opus) – files: `Text/RichText.cs`, `protocol.h`, C# mirror.
2. Nodes + equality + tests (Sonnet) – files: `Nodes/Text/*`, `src/VL.Qt.Tests`.
3. Native document build + slot ranges (Opus) – files: `rich_text_item.cpp`.
4. `TextNode` wiring + snapshot (Sonnet).
5. Docs + help patch (Sonnet, `vvvv-fileformat` + `vvvv-pad-layout`).

## Verification

Gate of `AGENTS.md` (see overview); SmokeTest hook counts char-format re-applications; a person checks the help patch (`manual-check`).
