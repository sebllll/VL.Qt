// VL.Qt base style: Tumbler. Frame = background (padding area), Text = the rows (they fade towards the edges), Track fill
// colour = the band behind the current row. AUTO_SIZE: the width of the widest row plus padding, the height
// visibleItemCount rows of 1.5 text heights. "Pressed" = the wheel moves. Values from the attached VlStyle (see Button.qml).
import QtQuick
import QtQuick.Controls.impl
import QtQuick.Templates as T
import VLQt.Style

T.Tumbler {
    id: control

    readonly property real rowHeight: Math.ceil(metrics.height * 1.5)
    // The widest row (the model is a string list), at least one text height.
    readonly property real widestRow: {
        let w = metrics.height
        const items = control.model
        if (items && items.length !== undefined)
            for (let i = 0; i < items.length; ++i)
                w = Math.max(w, metrics.advanceWidth(String(items[i])))
        return w
    }
    readonly property real __delegateHeight: availableHeight / visibleItemCount

    VlStyle.state: VlStyle.stateOf(control.enabled, control.moving, false, false)

    implicitWidth: Math.max(VlStyle.frame.minWidth, implicitBackgroundWidth + leftInset + rightInset,
                            widestRow + leftPadding + rightPadding)
    implicitHeight: Math.max(VlStyle.frame.minHeight, implicitBackgroundHeight + topInset + bottomInset,
                             visibleItemCount * rowHeight + topPadding + bottomPadding)

    padding: 0
    leftPadding: VlStyle.frame.paddingX
    rightPadding: VlStyle.frame.paddingX
    topPadding: VlStyle.frame.paddingY
    bottomPadding: VlStyle.frame.paddingY
    font: VlStyle.text.font

    FontMetrics {
        id: metrics
        font: control.font
    }

    delegate: Text {
        required property var modelData
        required property int index

        text: modelData
        font: control.font
        color: control.VlStyle.text.color
        opacity: 1.0 - Math.abs(Tumbler.displacement) / (control.visibleItemCount / 2)
        horizontalAlignment: Text.AlignHCenter
        verticalAlignment: Text.AlignVCenter
        elide: Text.ElideRight
    }

    contentItem: TumblerView {
        model: control.model
        delegate: control.delegate
        path: Path {
            startX: control.contentItem.width / 2
            startY: -control.__delegateHeight / 2

            PathLine {
                x: control.contentItem.width / 2
                y: (control.visibleItemCount + 1) * control.__delegateHeight - control.__delegateHeight / 2
            }
        }
    }

    background: Rectangle {
        color: control.VlStyle.frame.color
        radius: control.VlStyle.frame.radius
        border.color: control.VlStyle.frame.borderColor
        border.width: control.VlStyle.frame.borderWidth

        // The band behind the current row (the middle one).
        Rectangle {
            x: control.leftPadding
            y: control.topPadding + (control.availableHeight - control.__delegateHeight) / 2
            width: control.availableWidth
            height: control.__delegateHeight
            radius: control.VlStyle.track.radius
            color: control.VlStyle.track.fillColor
        }
    }
}
