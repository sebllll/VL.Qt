#pragma once
// PositionerAlign: the cross-axis alignment of a Row or Column. Qt's positioners only set the main axis (Row: x,
// Column: y) and have no cross-axis alignment; this child object of the positioner sets the other coordinate of the
// children after every positioning pass and on a size change of the cross axis. Like Qt's own positioners it skips
// children that are not visible (VISIBLE off: no space and no alignment, they are aligned when they come back).
// A visible child that Qt skips for its size 0 and so never positions, such as the host of a Popup, gets the
// main-axis coordinate of its slot too: where the next laid-out child starts.
// Private Qt API: QQuickBasePositioner, QQuickItemPrivate::childItems and explicitVisible; check on Qt updates (list:
// elements/elements.h).
#include <QtCore/QObject>
#include <QtCore/QPointer>
#include <QtCore/QtTypes>
#include <QtQuick/QQuickItem>

#include <vector>

class QQuickBasePositioner;
class QQuickFlow;

namespace vlqt {

class PositionerAlign : public QObject
{
    Q_OBJECT
public:
    enum class Axis { Horizontal, Vertical }; // the axis that is aligned: Column aligns x, Row aligns y

    // Owned by the positioner (QObject child), so it dies with it.
    PositionerAlign(QQuickBasePositioner* positioner, Axis axis);

    // 0 = start (Left/Top), 0.5 = center, 1 = end (Right/Bottom) of the content extent; aligns at once.
    void setFactor(qreal factor);

    // The helper of a positioner made by makePositioner, nullptr for another item.
    static PositionerAlign* of(QObject* positioner);

private:
    void align();

    QQuickBasePositioner* m_positioner;
    Axis m_axis;
    qreal m_factor = 0;
};

// FlowAlign: the alignment of a Flow. Qt's Flow wraps and positions both axes but has no alignment. After every
// positioning pass it reads where Qt put the children (the raw positions, which also give the lines), keeps them and
// moves the children from there: each line along the wrapping side inside the content extent (Left To Right: in the
// width by HORIZONTAL_ALIGNMENT; Top To Bottom: in the height by VERTICAL_ALIGNMENT) and each child across inside its
// line (the thickness of a line is its largest child) by the other alignment. Invisible and empty children take no
// space in Qt and are left alone. Private Qt API: QQuickFlow (paddings, flow, positioningComplete) and
// QQuickItemPrivate::childItems and explicitVisible; check on Qt updates (list: elements/elements.h).
class FlowAlign : public QObject
{
    Q_OBJECT
public:
    // Owned by the flow (QObject child), so it dies with it.
    explicit FlowAlign(QQuickFlow* flow);

    // 0 = start (Left/Top), 0.5 = center, 1 = end (Right/Bottom); align at once.
    void setHorizontalFactor(qreal factor);
    void setVerticalFactor(qreal factor);

    // The helper of a flow made by makeFlow, nullptr for another item.
    static FlowAlign* of(QObject* flow);

private:
    struct Placed
    {
        QPointer<QQuickItem> item;
        QPointF raw; // where Qt put it
        int line = 0;
    };

    void capture();
    void align();

    QQuickFlow* m_flow;
    qreal m_horizontal = 0;
    qreal m_vertical = 0;
    std::vector<Placed> m_placed;
};

} // namespace vlqt
