/* elements/group_item.h - GroupItem, the item of a Group: its group bounds are the bounding box of its children. */
#pragma once

#include <QtCore/QPointer>
#include <QtQuick/QQuickItem>

#include <functional>
#include <memory>
#include <vector>

class QQuickShaderEffectSource;

namespace vlqt {

struct TransformState; // elements/geometry.h

// Group ("Group frame" in protocol.h): an Item whose implicit size is its group bounds = bounding box of the children
// (mapped through their x/y AND transform, unlike Qt's childrenRect; a child Group with its own group bounds) and of its
// own origin. With Auto Size on the bounds may start left of / above the origin (xf->ox/oy < 0): width/height = size of
// the bounds, hit area (contains) and clip follow them, the anchor resolves against them (Left/Top stay at the origin,
// see anchorPoint). Recomputed in updatePolish (once per frame, before sync) after a child moved, resized, was
// shown/hidden, added/removed, got a new matrix (Elements::writeTransform pokes the parent, Qt has no public signal for
// transform changes) or, as a Group, moved its bounds inside its item (updatePolish and setAutoSize poke the parent).
class GroupItem final : public QQuickItem
{
public:
    std::shared_ptr<TransformState> xf; // Elements::initGeometry
    std::function<void()> placed;       // re-places the group after the origin of its bounds changed (initGeometry)
    // The content group of a host (ScrollView, type_layout_containers.cpp): called after the extent changed.
    std::function<void()> extentChanged;
    QPointer<QObject> effectHolder;     // first stage of the effect chain (Elements::setEffectChain): frameLeft/frameTop follow the bounds

    // Takes a proxy that the effects may still sample in this frame; its owner deletes it after the next frame.
    using RetireProxy = std::function<void(QQuickItem*)>;
    // Group as texture (ShaderEffect Input or texture uniform): one hidden QQuickShaderEffectSource whose sourceRect is the
    // group bounds, shared by all uses and refcounted. The first acquire creates it under proxyParent; a destroyed Group
    // hands it to retire. Returns the proxy.
    QQuickItem* acquireProxy(QQuickItem* proxyParent, const RetireProxy& retire);
    // Drops one use; the last one hands the proxy to retire. A release without an acquire is a programming error.
    void releaseProxy(const RetireProxy& retire);
    // The proxy while it is acquired, else nullptr.
    QQuickItem* proxy() const;

    // The effect chain's padding covers the part of the bounds left of / above the origin (effects/effect_chain.cpp); the
    // ShaderEffect proxy samples exactly the bounds. Called on every change of the bounds (origin, size, anchor, Auto Size).
    void syncEffectBounds();

    ~GroupItem() override;

    void setAutoSize(bool on);

    // The extent of the children from the origin (0, 0): the right and bottom edge of the group bounds, never negative. Unlike the
    // implicit size it does not count what lies left of / above the origin.
    QSizeF extent() const { return extent_; }

    // The group bounds have to be recomputed (next polish).
    void invalidate()
    {
        dirty_ = true;
        polish();
    }

protected:
    void itemChange(ItemChange change, const ItemChangeData& data) override;
    void updatePolish() override;
    bool contains(const QPointF& point) const override;
    QRectF clipRect() const override;

private:
    // Children lie outside (0, 0, w, h): events there have to reach them. Qt skips an item with its whole subtree for a position
    // outside its (0, 0, w, h) once it found that all children lie inside their parents. It asks clipRect() for that, which is
    // the group bounds here, and a parent sees only the (0, 0, w, h) of the Group. So the answer is set to "outside" for the
    // Group and all its ancestors, which Qt never takes back, and again when one of them gets another parent. An item with
    // Clip on is still skipped.
    void passInputOutside();

    bool autoSize_ = true;
    bool dirty_ = true;
    QSizeF extent_;
    // Kept here alone: proxyRefs_ >= 0, proxy_ only while proxyRefs_ > 0, proxyRetire_ connected while proxy_ exists.
    QPointer<QQuickShaderEffectSource> proxy_; // texture of the whole group bounds for ShaderEffects
    int proxyRefs_ = 0;                        // Input/texture uniform uses of proxy_
    QMetaObject::Connection proxyRetire_;      // destroyed -> retire proxy_, dropped on the last release
    std::vector<QMetaObject::Connection> outsideWatch_; // parentChanged of this and all ancestors; empty = passInputOutside not needed yet
};

/* The item is a Group (GROUP, GroupItem). */
bool isGroup(const QQuickItem* item);
/* Texture source of a Group used as ShaderEffect Input or texture uniform: a hidden QQuickShaderEffectSource
 * whose sourceRect is the group bounds (GroupItem::acquireProxy); nullptr for other items or a Group without one.
 * Read by ShaderItem on the render thread during sync (GUI thread blocked). */
QQuickItem* groupTextureSource(const QQuickItem* item);
/* Group: kind of bounds of AUTO_SIZE (applySize); no-op for other items. */
void setGroupAutoSize(QQuickItem* item, bool on);
// A child's matrix or own bounds changed: its parent Group recomputes its bounds (no-op for other parents).
void pokeGroup(const QQuickItem* item);

} // namespace vlqt
