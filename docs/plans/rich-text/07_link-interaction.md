# 07 – `Link` interaction (Issue #TBD)

## Goal

The patch knows which link is under the pointer and which was clicked.

## Context

Links come from Html (04) and from `Span.Link` (06); `RichTextItem::anchorAt(QPointF)` (04) does the hit test. Interaction nodes are opt-in and report through feedback channels, see `docs/design/events-and-interaction.md`. Overview: [00_overview.md](00_overview.md).

## Dependencies

- needs: 06  · blocks: 09

## Files

- new: `src/VL.Qt/Elements/Interactions/LinkInteraction.cs`, `src/VL.Qt/Nodes/Interaction/LinkNode.cs`
- change: `src/VL.Qt/…/FeedbackChannels.cs`
- new: native handler in `src/VL.Qt.Native/qml/handlers/` or C++ next to `rich_text_item`, using `anchorAt`
- change: `protocol.h` + C# mirror (`EVENT_LINK_HOVERED`, `EVENT_LINK_CLICKED`, UTF-8 payload)
- change: `docs/text.md`, `docs/design/events-and-interaction.md`
- new: `help/Qt/HowTo React to Links.vl`, line in `help/Help.xml`

## Interfaces

- `Link(Input: Interaction)` with `Hovered Link` (channel, string; state, empty when none) and `On Link Click` (channel, string; event with the address).
- Opt-in like every Interaction node; VL.Qt opens no browser.

## Acceptance

- [ ] SmokeTest pointer test hovers and clicks a link in Html and in a `Span`
- [ ] On a plain `Text` the node does nothing and says so once through `NodeErrors`
- [ ] Help patch (`manual-check`), docs, snapshot

## Task cut

1. Event wire + native hit test (Sonnet) – files: `protocol.h`, native handler.
2. C# interaction + node + channels (Sonnet).
3. SmokeTest pointer test (Sonnet).
4. Docs + help patch (Sonnet, `vvvv-fileformat` + `vvvv-pad-layout`).

## Verification

Gate of `AGENTS.md` (see overview); SmokeTest pointer test; a person hovers and clicks in the help patch (`manual-check`).
