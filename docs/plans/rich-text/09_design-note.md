# 09 – Design note and cleanup (Issue #462)

## Goal

The reasons for the rich-text design live in `docs/design/rich-text.md`; the brainstorm file is gone.

## Context

The brainstorm is [docs/topics/rich-text.md](../../topics/rich-text.md); the build decisions are in [00_overview.md](00_overview.md) ("Decisions") and in what the packages found (research page of 01 and 10, role detection of 05, one text style type of 03b).

## Dependencies

- needs: 07 (and 08 if it was done), 10 (Curve profile for the limits of `Render Type`)  · blocks: –

## Files

- new: `docs/design/rich-text.md` (from `docs/design/_template.md`: content of the topic doc plus what the build decided)
- change: `docs/design/README.md` and `docs/README.md` (index), `docs/design/nodeset.md` (row "Styled and rich text")
- delete: `docs/topics/rich-text.md` (and `docs/topics/` if empty)

## Interfaces

None.

## Acceptance

- [ ] Design note follows the template and links the research page of 01
- [ ] Indexes and `nodeset.md` point to it; no link to the deleted topic file remains

## Task cut

1. One Sonnet task.

## Verification

`python tools/check-source-rules.py`; search for `topics/rich-text` finds nothing.
