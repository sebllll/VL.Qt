# 06 – `RichText` chain and the `Rich Text` pin (Issue #TBD)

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
