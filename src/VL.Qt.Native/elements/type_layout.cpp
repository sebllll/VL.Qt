// Private Qt API: QQuickRow, QQuickColumn, QQuickGrid, QQuickFlow (qquickpositioners_p.h); check on Qt updates (list: elements/elements.h).
#include "elements/element_types.h"
#include "elements/geometry.h"
#include "elements/positioner_align.h"

#include <QtQml/QQmlParserStatus>
#include <QtQuick/private/qquickpositioners_p.h> // QQuickRow, QQuickColumn, QQuickGrid, QQuickFlow: built in C++, typed setters

#include <utility>

namespace vlqt {

namespace {

// ---------------------------------------------------------------------------------------------
// Row/Column: Qt positioners (QtQuick Row/Column, not QtQuick.Layouts) built in C++ and written through their typed
// setters, no QML file and no JavaScript. They only set the main-axis coordinate (Column: y, Row: x) and never touch
// child sizes, so the SIZE of a child stays its size. Positioners have no cross-axis alignment: PositionerAlign (a child
// object of the positioner) adds it, CHILD_ALIGNMENT (Qt::AlignmentFlag, = C# HorizontalAlignment / VerticalAlignment)
// sets its factor. Children with width or height 0 or visible false take no space (Qt skips them); PositionerAlign
// skips the invisible ones as well. The layout owns x/y of its children (no anchor placement, ANCHOR is only the pivot).
// TRANSFORM of a child stays visual: it acts in the child's local coordinates after positioning
// and does not move siblings.

// The QML creation order, as for a Row {} element: classBegin, properties (setup), componentComplete (the positioner
// does not position before that).
template <class Positioner, class Setup>
QQuickItem* makePositioner(Setup setup)
{
    auto* p = new Positioner();
    QQmlParserStatus* status = p;
    status->classBegin();
    setup(p);
    status->componentComplete();
    return p;
}

QQuickItem* makeColumn()
{
    return makePositioner<QQuickColumn>([](QQuickColumn* p) { new PositionerAlign(p, PositionerAlign::Axis::Horizontal); });
}

QQuickItem* makeRow()
{
    return makePositioner<QQuickRow>([](QQuickRow* p) { new PositionerAlign(p, PositionerAlign::Axis::Vertical); });
}

QQuickBasePositioner* positionerOf(ElementEntry& n) { return static_cast<QQuickBasePositioner*>(n.item); }

bool setSpacing(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    positionerOf(n)->setSpacing(v.f[0]);
    return true;
}

bool setPadding(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    positionerOf(n)->setPadding(v.f[0]);
    n.padding = v.f[0];
    return true;
}

// Only the three flags of the axis are accepted (others -> ApplyBadValue).
template <int Start, int End, int Center>
bool setChildAlignment(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (!checkEnum<Start, End, Center>(v, err))
        return false;
    PositionerAlign::of(n.item)->setFactor(v.i == Start ? 0 : v.i == End ? 1 : 0.5);
    return true;
}

std::vector<PropDef> columnProps()
{
    return {
        {VLQT_PROPERTY_SPACING, VLQT_VALUE_TYPE_F32, setSpacing, nullptr},
        {VLQT_PROPERTY_PADDING, VLQT_VALUE_TYPE_F32, setPadding, nullptr},
        // Qt::AlignLeft/Right/HCenter (= C# HorizontalAlignment)
        {VLQT_PROPERTY_CHILD_ALIGNMENT, VLQT_VALUE_TYPE_I32, setChildAlignment<Qt::AlignLeft, Qt::AlignRight, Qt::AlignHCenter>, nullptr},
    };
}

std::vector<PropDef> rowProps()
{
    return {
        {VLQT_PROPERTY_SPACING, VLQT_VALUE_TYPE_F32, setSpacing, nullptr},
        {VLQT_PROPERTY_PADDING, VLQT_VALUE_TYPE_F32, setPadding, nullptr},
        // Qt::AlignTop/Bottom/VCenter (= C# VerticalAlignment)
        {VLQT_PROPERTY_CHILD_ALIGNMENT, VLQT_VALUE_TYPE_I32, setChildAlignment<Qt::AlignTop, Qt::AlignBottom, Qt::AlignVCenter>, nullptr},
    };
}

// ---------------------------------------------------------------------------------------------
// Grid/Flow: Qt positioners like Row/Column (same rules for SIZE, VISIBLE, TRANSFORM and ANCHOR of the children).
// Grid has its own cell alignment (horizontal/verticalItemAlignment, computed by Qt in C++) and spacing per axis
// (SPACING is vec2 here: column gap, row gap). Flow has no alignment of its own: FlowAlign (a child object of
// the flow, like PositionerAlign) aligns the lines and the children in them after Qt's pass (docs/coordinates.md, Grid and Flow).

// Qt's default is 4 columns; the C# record's is 3.
constexpr int defaultGridColumns = 3;

QQuickItem* makeGrid()
{
    return makePositioner<QQuickGrid>([](QQuickGrid* g) {
        g->setColumns(defaultGridColumns);
        g->setProperty("_vlqtColumns", defaultGridColumns);
        g->setProperty("_vlqtRows", 0);
    });
}

QQuickItem* makeFlow()
{
    return makePositioner<QQuickFlow>([](QQuickFlow* f) { new FlowAlign(f); });
}

QQuickGrid* gridOf(ElementEntry& n) { return static_cast<QQuickGrid*>(n.item); }
QQuickFlow* flowOf(ElementEntry& n) { return static_cast<QQuickFlow*>(n.item); }

// COLUMNS and ROWS as sent, <= 0 = not set (-1 in Qt: from the other count and the child count). Both unset would be
// Qt's 4 columns; here it is one row. The requested counts are kept on the item because each SET brings only one.
void applyGridCounts(QQuickGrid* g)
{
    const int columns = g->property("_vlqtColumns").toInt();
    const int rows = g->property("_vlqtRows").toInt();
    g->setColumns(columns > 0 ? columns : -1);
    g->setRows(rows > 0 ? rows : columns > 0 ? -1 : 1);
}

bool setColumns(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    gridOf(n)->setProperty("_vlqtColumns", v.i);
    applyGridCounts(gridOf(n));
    return true;
}

bool setRows(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    gridOf(n)->setProperty("_vlqtRows", v.i);
    applyGridCounts(gridOf(n));
    return true;
}

bool setGridSpacing(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
    gridOf(n)->setColumnSpacing(v.f[0]);
    gridOf(n)->setRowSpacing(v.f[1]);
    return true;
}

bool setGridDirection(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (!checkEnum<QQuickGrid::LeftToRight, QQuickGrid::TopToBottom>(v, err))
        return false;
    gridOf(n)->setFlow(static_cast<QQuickGrid::Flow>(v.i));
    return true;
}

bool setGridHAlign(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (!checkEnum<Qt::AlignLeft, Qt::AlignRight, Qt::AlignHCenter>(v, err))
        return false;
    gridOf(n)->setHItemAlign(static_cast<QQuickGrid::HAlignment>(v.i));
    return true;
}

bool setGridVAlign(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (!checkEnum<Qt::AlignTop, Qt::AlignBottom, Qt::AlignVCenter>(v, err))
        return false;
    gridOf(n)->setVItemAlign(static_cast<QQuickGrid::VAlignment>(v.i));
    return true;
}

// The direction decides which side Auto Size takes from SIZE (applyFlowSize), so the size is applied again.
bool setFlowDirection(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (!checkEnum<QQuickFlow::LeftToRight, QQuickFlow::TopToBottom>(v, err))
        return false;
    flowOf(n)->setFlow(static_cast<QQuickFlow::Flow>(v.i));
    applySize(n);
    return true;
}

template <bool Horizontal, int Start, int End, int Center>
bool setFlowAlignment(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    if (!checkEnum<Start, End, Center>(v, err))
        return false;
    const qreal factor = v.i == Start ? 0 : v.i == End ? 1 : 0.5;
    if constexpr (Horizontal)
        FlowAlign::of(n.item)->setHorizontalFactor(factor);
    else
        FlowAlign::of(n.item)->setVerticalFactor(factor);
    return true;
}

// Auto Size of a Flow: the side it wraps at comes from SIZE (left to right: the width), the other is implicit.
void applyFlowSize(ElementEntry& n)
{
    auto* f = flowOf(n);
    if (f->flow() == QQuickFlow::LeftToRight) {
        f->setWidth(n.size[0]);
        f->resetHeight();
    } else {
        f->resetWidth();
        f->setHeight(n.size[1]);
    }
}

std::vector<PropDef> gridProps()
{
    return {
        {VLQT_PROPERTY_COLUMNS, VLQT_VALUE_TYPE_I32, setColumns, nullptr},
        {VLQT_PROPERTY_ROWS, VLQT_VALUE_TYPE_I32, setRows, nullptr},
        {VLQT_PROPERTY_FLOW_DIRECTION, VLQT_VALUE_TYPE_I32, setGridDirection, nullptr},
        {VLQT_PROPERTY_SPACING, VLQT_VALUE_TYPE_VEC2, setGridSpacing, nullptr},
        {VLQT_PROPERTY_PADDING, VLQT_VALUE_TYPE_F32, setPadding, nullptr},
        {VLQT_PROPERTY_HORIZONTAL_ALIGNMENT, VLQT_VALUE_TYPE_I32, setGridHAlign, nullptr},
        {VLQT_PROPERTY_VERTICAL_ALIGNMENT, VLQT_VALUE_TYPE_I32, setGridVAlign, nullptr},
    };
}

std::vector<PropDef> flowProps()
{
    return {
        {VLQT_PROPERTY_FLOW_DIRECTION, VLQT_VALUE_TYPE_I32, setFlowDirection, nullptr},
        {VLQT_PROPERTY_SPACING, VLQT_VALUE_TYPE_F32, setSpacing, nullptr},
        {VLQT_PROPERTY_PADDING, VLQT_VALUE_TYPE_F32, setPadding, nullptr},
        {VLQT_PROPERTY_HORIZONTAL_ALIGNMENT, VLQT_VALUE_TYPE_I32, setFlowAlignment<true, Qt::AlignLeft, Qt::AlignRight, Qt::AlignHCenter>, nullptr},
        {VLQT_PROPERTY_VERTICAL_ALIGNMENT, VLQT_VALUE_TYPE_I32, setFlowAlignment<false, Qt::AlignTop, Qt::AlignBottom, Qt::AlignVCenter>, nullptr},
    };
}

TypeDef positioner(quint16 id, const char* name, QQuickItem* (*make)(), std::vector<PropDef> props)
{
    TypeDef t{id, name, nullptr, std::move(props), make};
    t.autoSize = AutoSize::Always; // implicit size = content + padding
    t.layout = true;
    t.container = true;
    return t;
}

} // namespace

TypeDef rowType()
{
    return positioner(VLQT_ELEMENT_TYPE_ROW, "ROW", makeRow, rowProps());
}

TypeDef columnType()
{
    return positioner(VLQT_ELEMENT_TYPE_COLUMN, "COLUMN", makeColumn, columnProps());
}

TypeDef gridType()
{
    return positioner(VLQT_ELEMENT_TYPE_GRID, "GRID", makeGrid, gridProps());
}

TypeDef flowType()
{
    TypeDef t = positioner(VLQT_ELEMENT_TYPE_FLOW, "FLOW", makeFlow, flowProps());
    t.applyImplicitSize = applyFlowSize;
    return t;
}

} // namespace vlqt
