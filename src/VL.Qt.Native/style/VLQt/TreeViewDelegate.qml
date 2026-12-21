// VL.Qt base style: TreeViewDelegate, the look of a TreeView row (qml/elements/TreeViewElement.qml): the indentation by depth and the
// indicator of a row with children, a triangle that points right (collapsed) or down (expanded) in the Indicator color and size of the
// TreeView's style (VlStyle.source: the view). Leaves keep the room of the indicator, so the contents of one level line up. No
// background: the patched content of the row draws the row. A tap on the indicator toggles the row.
import QtQuick
import QtQuick.Shapes
import QtQuick.Templates as T
import VLQt.Style

T.TreeViewDelegate {
    id: control

    required property int row

    VlStyle.source: control.treeView ? control.treeView.VlStyle : null
    VlStyle.state: VlStyle.stateOf(control.enabled, false, false, false)

    readonly property real vlqtIndicatorSize: VlStyle.indicator.size > 0 ? VlStyle.indicator.size : 12

    indentation: 20
    leftMargin: 0
    rightMargin: 0
    spacing: Math.round(vlqtIndicatorSize * 0.5)
    padding: 0
    leftPadding: leftMargin + depth * indentation + vlqtIndicatorSize + spacing
    rightPadding: rightMargin

    implicitWidth: leftPadding + implicitContentWidth + rightPadding
    implicitHeight: Math.max(implicitContentHeight, vlqtIndicatorSize)

    // The indicator is an item of its own: the template's indicator toggles only with TableView's pointer navigation, which the
    // element turns off (QtNative owns current and selection), and swallows the press then (SmokeTest tree-view).
    indicator: null

    Item {
        z: 1
        x: control.leftMargin + control.depth * control.indentation
        y: (control.height - height) / 2
        implicitWidth: control.vlqtIndicatorSize
        implicitHeight: control.vlqtIndicatorSize
        visible: control.hasChildren

        // A tap toggles the row: press and release within the drag distance, watched with a passive grab like in ItemViewSlot.qml,
        // so a drag still scrolls the view.
        PointHandler {
            property bool vlqtDown: false
            property bool vlqtMoved: false
            property point vlqtStart
            onActiveChanged: {
                if (active) {
                    vlqtDown = true
                    vlqtMoved = false
                    vlqtStart = point.scenePosition
                } else if (vlqtDown) {
                    vlqtDown = false
                    if (!vlqtMoved && control.treeView)
                        control.treeView.toggleExpanded(control.row)
                }
            }
            onPointChanged: if (vlqtDown && Math.hypot(point.scenePosition.x - vlqtStart.x, point.scenePosition.y - vlqtStart.y)
                                >= Qt.styleHints.startDragDistance) vlqtMoved = true
            onCanceled: vlqtDown = false
        }

        Shape {
            anchors.fill: parent
            rotation: control.expanded ? 90 : 0
            preferredRendererType: Shape.CurveRenderer
            ShapePath {
                strokeWidth: -1
                fillColor: control.VlStyle.indicator.color
                startX: control.vlqtIndicatorSize * 0.3
                startY: control.vlqtIndicatorSize * 0.2
                PathLine { x: control.vlqtIndicatorSize * 0.78; y: control.vlqtIndicatorSize * 0.5 }
                PathLine { x: control.vlqtIndicatorSize * 0.3; y: control.vlqtIndicatorSize * 0.8 }
                PathLine { x: control.vlqtIndicatorSize * 0.3; y: control.vlqtIndicatorSize * 0.2 }
            }
        }
    }
}
