// TextArea element (type_controls.cpp): a ScrollView (the element, it carries the attached VlStyle) with a TextArea inside.
// The frame is the ScrollView's background, the TextArea draws only text, selection and placeholder, all from the
// ScrollView's VlStyle (there is no style/VLQt/TextArea.qml: the style attaches to the item SET_STYLE addresses). Scroll
// bars show on overflow. Value input: vlqtUserCount / vlqtUserValue are the generic user-value channel (see "Value inputs"
// in type_controls.cpp), committed on focus loss (editingFinished; Enter starts a new line) only if the text differs from
// the last set or committed one (vlqtCommitted, see TextFieldElement.qml). wrap = TextEdit.Wrap, else NoWrap.
// AUTO_SIZE on: width = 24 average characters (the text wraps at it), height follows the text.
import QtQuick
import QtQuick.Controls
import VLQt.Style
ScrollView {
  id: view
  property bool wrap: true
  property alias text: area.text
  property alias placeholderText: area.placeholderText
  property alias readOnly: area.readOnly
  property string vlqtCommitted: ""
  property int vlqtUserCount: 0
  property string vlqtUserValue: ""

  VlStyle.state: VlStyle.stateOf(view.enabled, area.activeFocus, area.hovered, false)

  padding: 0
  leftPadding: VlStyle.frame.paddingX
  rightPadding: VlStyle.frame.paddingX
  topPadding: VlStyle.frame.paddingY
  bottomPadding: VlStyle.frame.paddingY
  implicitWidth: Math.max(VlStyle.frame.minWidth, 24 * metrics.averageCharacterWidth + leftPadding + rightPadding)
  implicitHeight: Math.max(VlStyle.frame.minHeight, area.contentHeight + topPadding + bottomPadding)

  background: Rectangle {
    color: view.VlStyle.frame.color
    radius: view.VlStyle.frame.radius
    border.color: view.VlStyle.frame.borderColor
    border.width: view.VlStyle.frame.borderWidth
  }

  FontMetrics {
    id: metrics
    font: area.font
  }

  TextArea {
    id: area
    padding: 0
    background: null
    // Wrapping breaks at the view's width; without wrap the text keeps its own width and the view scrolls sideways.
    width: view.wrap ? view.availableWidth : Math.max(implicitWidth, view.availableWidth)
    hoverEnabled: true
    selectByMouse: true
    wrapMode: view.wrap ? TextEdit.Wrap : TextEdit.NoWrap
    font: view.VlStyle.text.font
    color: view.VlStyle.text.color
    selectionColor: view.VlStyle.track.fillColor
    selectedTextColor: view.VlStyle.text.color
    placeholderTextColor: Qt.rgba(view.VlStyle.text.color.r, view.VlStyle.text.color.g, view.VlStyle.text.color.b, view.VlStyle.text.color.a * 0.5)
    onEditingFinished: {
      if (text !== view.vlqtCommitted) {
        view.vlqtCommitted = text
        view.vlqtUserValue = text
        ++view.vlqtUserCount
      }
    }
  }
}
