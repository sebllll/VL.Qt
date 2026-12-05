/* elements/element_entry.h - the record of a scene for one created element (owned by the Scene's id table). */
#pragma once

#include "scene/measure.h"

#include <QtCore/QPointer>
#include <QtCore/QtTypes>

#include <memory>
#include <vector>

class QObject;
class QQuickItem;
class QQuickMatrix4x4; // QtQuick/private/qquicktranslate_p.h

namespace vlqt {

class EffectChain;     // effects/effect_chain.h
struct NavState;       // elements/type_navigation.cpp
struct LayoutState;    // elements/type_layout_containers.cpp
struct TextStyleTable; // elements/text_style.h
struct TransformState; // elements/geometry.h
struct TypeDef;        // elements/element_types.h

/* State of one created element (owned by the Scene's id table). A plain record: made only by Scene::makeEntry (one
 * creation point, scene/scene.cpp), which fills `xf` before the entry enters the table. Every field has a default
 * initializer: a new field needs no change at the creation point. */
struct ElementEntry {
    QQuickItem* item = nullptr;
    quint16 type = 0;
    const TypeDef* def = nullptr;      // the entry of the type table for `type`; never null for an entry in Scene::nodes (Scene::makeEntry)
    quint32 feedbackId = 0;            // BIND feedbackId (0 = unbound), see scene/measure.h
    QQuickMatrix4x4* transform = nullptr; // Matrix4x4, appended to item.transform on the first TRANSFORM or drag offset
    // TRANSFORM + ANCHOR as sent; never null for an entry in Scene::nodes (set by Scene::makeEntry via
    // Elements::initGeometry), so no check
    std::shared_ptr<TransformState> xf;
    SentState sent;              // last EVENT_MEASURED / EVENT_SCENE_BOUNDS sent for sink
    QQuickItem* effectSource = nullptr; // SHADER: current source item (see Elements::clearEffectSource)
    std::vector<QPointer<QQuickItem>> textureGroups; // SHADER: Groups of texture uniforms, one proxy reference each
    QQuickItem* navHost = nullptr;      // the host (navigation widget, layout container) this element is attached to through TypeDef::attachChild
    std::shared_ptr<NavState> nav;      // host types: the children in order and what the type keeps (type_navigation.cpp), null until used
    std::shared_ptr<LayoutState> container; // layout containers: the same for Frame ... SplitView (type_layout_containers.cpp), null until used
    std::vector<quint32> handlers;      // ids of the input handlers attached to this item, scene/handlers.h
    QObject* mask = nullptr;            // TextMask (Text items with input handlers), scene/handlers.h updateTextMask
    std::shared_ptr<TextStyleTable> textStyles; // TEXT, RICH_TEXT and widgets: style table of SET_TEXT_STYLES, null until the first one
    EffectChain* effectChain = nullptr; // SET_EFFECT_CHAIN: QObject child of item, null = no chain (layer off)
    QQuickItem* maskHost = nullptr;     // this node is attached as mask of a link of that element's chain (nullptr = not)
    bool maskHidden = false;            // attached, or detached and parked hidden under the root until REPARENT/DESTROY
    bool chainTexture = false;          // parked as texture of a chain link (layer on) until REPARENT, Scene::reparent
    bool autoSize = true;        // AUTO_SIZE (containers + Button, see applySize in geometry.cpp)
    float size[2] = {0, 0};      // last SIZE (w, h), so AUTO_SIZE can re-apply it
    quint32 transformEpoch = 0;  // counts SET TRANSFORM: a running drag re-bases its offset on 0 after one
    float padding = 0;           // PADDING of a Row/Column as last set (all four sides), read by the debug overlay instead of item->property("leftPadding")
    mutable float fontAscent = 0, fontDescent = 0; // QFontMetricsF of a Text's font for the debug overlay, valid while fontMetricsValid
    mutable bool fontMetricsValid = false;         // reset by every font change of a Text (type_text.cpp setFont)
    bool debug = false;          // DEBUG: drawn by the window's debug overlay (diagnostics/debug_overlay.h), set through Elements::setDebug
    bool enabled = true;         // VISIBLE (Enabled pin): Scene::reparent and setVisible in geometry.cpp combine it with QtNative's own hiding
    bool polled = false;         // Elements::pollsState: the poll reads media/error/clicks/user value of this type
    bool pollListed = false;     // its id is in MeasureState::pollIds (listPolled, scene/measure.h)
    quint32 measuredStamp = 0;   // MeasureState::measureStamp of the last poll that visited it (one visit per poll)
    quint32 polledStamp = 0;     // MeasureState::pollStamp of the last poll that read its state
};

} // namespace vlqt