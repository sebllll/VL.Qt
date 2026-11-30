// The tap handler of a Link: DragThreshold takes only a passive grab on press, so a Click (exclusive grab) at the same
// item still taps and the link still sees the release. LinkState clicks only if the release is on the pressed link.
import QtQuick
TapHandler { gesturePolicy: TapHandler.DragThreshold }
