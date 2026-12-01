/* elements/shape_item.h - ShapeItem, the item of a Shape: a QQuickShape with the CurveRenderer and one ShapePath
 * (built by makeShape in elements/type_shape.cpp). In a header for moc: Qt Quick finds the invalidateSceneGraph slot
 * by name.
 * Private Qt API: QQuickShape, QQuickShapePath, QQuickShapePrivate, QQuickShapePathPrivate; check on Qt updates
 * (list: elements/elements.h). */
#pragma once

#include <QtQuickShapes/private/qquickshape_p.h>

namespace vlqt {

class ShapePathElement;

class ShapeItem final : public QQuickShape
{
    Q_OBJECT
public:
    QQuickShapePath* path = nullptr;     // child of the item
    ShapePathElement* element = nullptr; // child of path

public slots:
    // Called by Qt Quick when it drops the scene graph of the window but keeps the window (cleanupNodesOnShutdown:
    // a grab before the first expose renders offscreen and then drops the nodes, also a device loss). The
    // CurveRenderer forgets its nodes with the paint node but builds new ones only for paths that change
    // (QQuickShapeCurveRenderer::setRootNode, Qt 6.12), so an unchanged shape would stay invisible. Marks the path
    // dirty as QQuickShape does for a new window (ItemSceneChange), the next polish builds the nodes again.
    void invalidateSceneGraph();
};

} // namespace vlqt
