// PageIndicator element (type_controls.cpp). Value input: vlqtUserCount / vlqtUserValue are the generic user-value channel
// (see "Value inputs" in type_controls.cpp). Qt's own `interactive` is not used: it changes currentIndex on a click without
// any signal, so a click could not be told from SET VALUE. The element does the click itself: with vlqtInteractive (the
// INTERACTIVE property) a tap on a dot sets currentIndex and reports its index, also when it is the current one.
// SET VALUE (vlqtIndex) and SET COUNT never report. dotPressed feeds the Pressed state of the style
// (style/VLQt/PageIndicator.qml, which also finds the dot under a point).
// Qt does not clamp currentIndex when the count drops below it, so currentIndex is derived: vlqtIndex (the requested index,
// from SET VALUE or a tap) clamped to the dots, -1 without dots (the contract of PageIndicatorNode). No signal for the clamp.
import QtQuick
import QtQuick.Controls
PageIndicator {
  id: control
  currentIndex: count > 0 ? Math.max(0, Math.min(vlqtIndex, count - 1)) : -1
  dotPressed: tap.pressed
  property int vlqtIndex: 0
  property bool vlqtInteractive: false
  property int vlqtUserCount: 0
  property int vlqtUserValue: 0

  TapHandler {
    id: tap
    enabled: control.vlqtInteractive && control.enabled
    onTapped: function(eventPoint) {
      const index = control.dotIndexAt(eventPoint.position.x, eventPoint.position.y)
      if (index < 0)
        return
      control.vlqtIndex = index
      control.vlqtUserValue = index
      ++control.vlqtUserCount
    }
  }
}
