// SwipeDelegate element (type_controls.cpp "Delegates"). Base style VLQt (style/VLQt/SwipeDelegate.qml). A completed swipe (swipe.opened)
// is counted per side in vlqtLeft / vlqtRight (EVENT_LEFT_ACTION / EVENT_RIGHT_ACTION by the poll, Elements::takeSwipeActions); with
// swipeBehavior 1 the delegate closes itself right after. The swipe position goes out as EVENT_VALUE f32 through the user-value channel
// ("Value inputs" in type_controls.cpp), also while it runs back; several changes between two polls give the last one. A new
// closeCounter closes the swipe (SET CLOSE).
import QtQuick
import QtQuick.Controls
SwipeDelegate {
  id: control
  property int swipeBehavior: 0
  property int closeCounter: 0
  property int vlqtLeft: 0
  property int vlqtRight: 0
  property int vlqtUserCount: 0
  property real vlqtUserValue: 0
  onCloseCounterChanged: swipe.close()
  swipe.onPositionChanged: { vlqtUserValue = swipe.position; ++vlqtUserCount }
  swipe.onOpened: {
    if (swipe.position > 0)
      ++vlqtLeft
    else
      ++vlqtRight
    if (swipeBehavior === 1)
      swipe.close()
  }
}
