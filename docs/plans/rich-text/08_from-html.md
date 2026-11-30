# 08 – `FromHtml` node (optional) (Issue #461)

> [!NOTE]
> Dropped on 2026-11-29, #461 closed: see the decision in [00_overview.md](00_overview.md#decisions). The plan stays as a record.

## Goal

Turn an HTML string into a `RichText` chain so it can be mixed with patched spans.

## Context

`RichText` and its runs come from 06; Html parsing must match what `Format = Html` (04) shows, so QtNative parses with `QTextDocument::setHtml`. Overview: [00_overview.md](00_overview.md).

## Dependencies

- needs: 06  · blocks: –

## Files

- new: `src/VL.Qt/Nodes/Text/FromHtmlNode.cs`
- change: `src/VL.Qt.Native/vlqt.h` + C# mirror (synchronous C API call; ownership of the returned buffer fixed in the head comment of `vlqt.h`)
- new/change: native walk of the document fragments into runs (next to `rich_text_item`)
- change: `docs/text.md`

## Interfaces

`FromHtml(Html: string) → RichText`; roles found as in 05.

## Acceptance

- [ ] Round trip of the 05 test HTML gives the same picture as `Format = Html`
- [ ] Docs and snapshot updated

## Task cut

1. C API + native walk (Sonnet) – files: `vlqt.h`, native walk.
2. Node + tests + docs (Sonnet).

## Verification

Gate of `AGENTS.md` (see overview), including the drift test of `vlqt.h`; SmokeTest image comparison of the round trip.
