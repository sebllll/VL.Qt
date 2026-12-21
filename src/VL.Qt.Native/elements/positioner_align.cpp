// Private Qt API: QQuickBasePositioner, QQuickFlow, QQuickItemPrivate::childItems and explicitVisible; check on Qt updates (list: elements/elements.h).
#include "elements/positioner_align.h"

#include <QtQuick/private/qquickitem_p.h>        // childItems and explicitVisible of the children
#include <QtQuick/private/qquickpositioners_p.h> // QQuickBasePositioner, QQuickFlow: paddings, flow, positioningComplete

#include <algorithm>

namespace vlqt {

PositionerAlign::PositionerAlign(QQuickBasePositioner* positioner, Axis axis)
    : QObject(positioner), m_positioner(positioner), m_axis(axis)
{
    connect(positioner, &QQuickBasePositioner::positioningComplete, this, &PositionerAlign::align);
    // The extent the children are aligned in: a Row's height, a Column's width (implicit = content while AUTO_SIZE is on).
    if (axis == Axis::Vertical)
        connect(positioner, &QQuickItem::heightChanged, this, &PositionerAlign::align);
    else
        connect(positioner, &QQuickItem::widthChanged, this, &PositionerAlign::align);
}

PositionerAlign* PositionerAlign::of(QObject* positioner)
{
    return positioner->findChild<PositionerAlign*>(QString(), Qt::FindDirectChildrenOnly);
}

void PositionerAlign::setFactor(qreal factor)
{
    if (m_factor == factor)
        return;
    m_factor = factor;
    align();
}

void PositionerAlign::align()
{
    const bool vertical = m_axis == Axis::Vertical;
    const qreal start = vertical ? m_positioner->topPadding() : m_positioner->leftPadding();
    const qreal end = vertical ? m_positioner->bottomPadding() : m_positioner->rightPadding();
    const qreal extent = (vertical ? m_positioner->height() : m_positioner->width()) - start - end;
    // Main axis: where the next laid-out child starts (Row: x, Column: y).
    qreal next = vertical ? m_positioner->leftPadding() : m_positioner->topPadding();
    for (QQuickItem* c : QQuickItemPrivate::get(m_positioner)->childItems) {
        if (!QQuickItemPrivate::get(c)->explicitVisible)
            continue;
        if (vertical)
            c->setY(start + (extent - c->height()) * m_factor);
        else
            c->setX(start + (extent - c->width()) * m_factor);
        if (c->width() > 0 && c->height() > 0)
            next = (vertical ? c->x() + c->width() : c->y() + c->height()) + m_positioner->spacing();
        else if (vertical)
            c->setX(next);
        else
            c->setY(next);
    }
}

FlowAlign::FlowAlign(QQuickFlow* flow) : QObject(flow), m_flow(flow)
{
    // A pass of Qt puts the children back to their raw positions: capture them and align again. A change of the size
    // moves the extent the lines are aligned in; Qt wraps again after it (and then completes a pass).
    connect(flow, &QQuickBasePositioner::positioningComplete, this, [this] {
        capture();
        align();
    });
    connect(flow, &QQuickItem::widthChanged, this, &FlowAlign::align);
    connect(flow, &QQuickItem::heightChanged, this, &FlowAlign::align);
}

FlowAlign* FlowAlign::of(QObject* flow)
{
    return flow->findChild<FlowAlign*>(QString(), Qt::FindDirectChildrenOnly);
}

void FlowAlign::setHorizontalFactor(qreal factor)
{
    if (m_horizontal == factor)
        return;
    m_horizontal = factor;
    align();
}

void FlowAlign::setVerticalFactor(qreal factor)
{
    if (m_vertical == factor)
        return;
    m_vertical = factor;
    align();
}

// Lines: Left To Right wraps down, so a new line starts where the y of the children changes; Top To Bottom wraps right
// (the x changes).
void FlowAlign::capture()
{
    const bool rows = m_flow->flow() == QQuickFlow::LeftToRight;
    m_placed.clear();
    int line = -1;
    qreal lineStart = 0;
    for (QQuickItem* c : QQuickItemPrivate::get(m_flow)->childItems) {
        if (!QQuickItemPrivate::get(c)->explicitVisible || c->width() <= 0 || c->height() <= 0)
            continue;
        const qreal across = rows ? c->y() : c->x();
        if (line < 0 || across != lineStart) {
            ++line;
            lineStart = across;
        }
        m_placed.push_back({c, c->position(), line});
    }
}

void FlowAlign::align()
{
    const bool rows = m_flow->flow() == QQuickFlow::LeftToRight;
    const qreal alongFactor = rows ? m_horizontal : m_vertical;
    const qreal acrossFactor = rows ? m_vertical : m_horizontal;
    const qreal extent = rows ? m_flow->width() - m_flow->leftPadding() - m_flow->rightPadding()
                              : m_flow->height() - m_flow->topPadding() - m_flow->bottomPadding();
    for (size_t first = 0; first < m_placed.size();) {
        size_t last = first;
        while (last + 1 < m_placed.size() && m_placed[last + 1].line == m_placed[first].line)
            ++last;
        // The line as Qt placed it: from its first child to the end of its last one, and its thickness.
        qreal begin = 0, end = 0, thickness = 0;
        bool alive = false;
        for (size_t i = first; i <= last; ++i) {
            const Placed& p = m_placed[i];
            if (!p.item)
                continue;
            const qreal from = rows ? p.raw.x() : p.raw.y();
            const qreal to = from + (rows ? p.item->width() : p.item->height());
            begin = alive ? std::min(begin, from) : from;
            end = alive ? std::max(end, to) : to;
            thickness = std::max(thickness, rows ? p.item->height() : p.item->width());
            alive = true;
        }
        const qreal alongShift = (extent - (end - begin)) * alongFactor;
        for (size_t i = first; i <= last; ++i) {
            const Placed& p = m_placed[i];
            if (!p.item)
                continue;
            const qreal acrossShift = (thickness - (rows ? p.item->height() : p.item->width())) * acrossFactor;
            if (rows)
                p.item->setPosition(QPointF(p.raw.x() + alongShift, p.raw.y() + acrossShift));
            else
                p.item->setPosition(QPointF(p.raw.x() + acrossShift, p.raw.y() + alongShift));
        }
        first = last + 1;
    }
}

} // namespace vlqt
