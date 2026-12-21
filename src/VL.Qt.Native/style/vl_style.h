/* style/vl_style.h - attached object VlStyle: the resolved style of one Controls element as a table field x state,
 * written by SET_STYLE (scene/commands.cpp), plus one text style per state written by SET_TEXT_STYLES (slot = state, built
 * into a QFont and a color with elements/text_style.cpp); read by the VL.Qt base style (style/VLQt/*.qml, module "VLQt").
 *
 * QML API (see docs/styles.md):
 *   VlStyle.state                 int, writable, default STYLE_STATE_NORMAL; the style binds it to stateOf(...)
 *   VlStyle.stateOf(enabled, pressed, hovered, checked)  rank Disabled > Pressed > Hovered > Checked > Normal
 *   VlStyle.frame.{color, borderColor, radius, borderWidth, paddingX, paddingY, minWidth, minHeight}
 *   VlStyle.text.{color, font}    font: QFont of the text style of the state (family, pixel size, weight, italic, letter
 *                                 spacing, underline, strikeout, axes, features); unset fields keep the QFont defaults
 *   VlStyle.textColor(state)      the text color of one state (SpinBox arrows)
 *   VlStyle.indicator.{color, borderColor, size, radius, borderWidth}
 *   VlStyle.track.{color, fillColor, thickness, radius}
 *   VlStyle.value(VlStyle.<Field>, state)   one value for a part with a state of its own (SpinBox arrows), see
 *                                 revision; Field = the protocol's style field ids as a Q_ENUM (VlStyle.IndicatorRadius)
 *   VlStyle.revision              int, counts table changes (NOTIFY), for bindings on value()
 *   VlStyle.source                the VlStyle of another object to take the whole table and the text styles from, now and at every change
 *                                 of it (the buttons of the Dialog bar follow the Dialog); the own state stays the own
 * The groups hold the values for the current state. Unset (field, state) -> (field, NORMAL) -> 0 / transparent. The text
 * styles have no fallback here: the sender (C# StyleWriter.WriteText) puts the complete style of each state into its slot.
 * Signals only on a real change; nothing is allocated per frame (cells are compared before they are written).
 * Attached per object, never inherited by children (C# resolves the inheritance). The one exception is a style scope
 * (setScope): the items Qt itself creates under its root (the Qt Quick dialogs of the system dialogs) get no SET_STYLE, so a
 * VlStyle of such an item that nothing was written to and that has no source takes the scope's style as its source, also
 * for an item created later (a delegate): VLQt controls there would otherwise draw transparent. */
#pragma once

#include "protocol.h"
#include "elements/text_style.h"

#include <QtCore/QObject>
#include <QtCore/QPointer>
#include <QtCore/QString>
#include <QtCore/QVariant>
#include <QtGui/QColor>
#include <QtGui/QFont>
#include <QtQml/qqml.h>

class QQuickItem;

#include <array>
#include <optional>

namespace vlqt {

class VlStyle;
struct Value; // elements/element_types.h

/* VlStyle.frame */
class VlStyleFrame : public QObject
{
    Q_OBJECT
    Q_PROPERTY(QColor color READ color NOTIFY changed)
    Q_PROPERTY(QColor borderColor READ borderColor NOTIFY changed)
    Q_PROPERTY(qreal radius READ radius NOTIFY changed)
    Q_PROPERTY(qreal borderWidth READ borderWidth NOTIFY changed)
    Q_PROPERTY(qreal paddingX READ paddingX NOTIFY changed)
    Q_PROPERTY(qreal paddingY READ paddingY NOTIFY changed)
    Q_PROPERTY(qreal minWidth READ minWidth NOTIFY changed)
    Q_PROPERTY(qreal minHeight READ minHeight NOTIFY changed)
public:
    explicit VlStyleFrame(VlStyle* style);
    QColor color() const;
    QColor borderColor() const;
    qreal radius() const;
    qreal borderWidth() const;
    qreal paddingX() const;
    qreal paddingY() const;
    qreal minWidth() const;
    qreal minHeight() const;
signals:
    void changed();
private:
    const VlStyle* m_style;
};

/* VlStyle.text */
class VlStyleText : public QObject
{
    Q_OBJECT
    Q_PROPERTY(QColor color READ color NOTIFY changed)
    Q_PROPERTY(QFont font READ font NOTIFY changed)
public:
    explicit VlStyleText(VlStyle* style);
    QColor color() const;
    QFont font() const;
signals:
    void changed();
private:
    const VlStyle* m_style;
};

/* VlStyle.indicator */
class VlStyleIndicator : public QObject
{
    Q_OBJECT
    Q_PROPERTY(QColor color READ color NOTIFY changed)
    Q_PROPERTY(QColor borderColor READ borderColor NOTIFY changed)
    Q_PROPERTY(qreal size READ size NOTIFY changed)
    Q_PROPERTY(qreal radius READ radius NOTIFY changed)
    Q_PROPERTY(qreal borderWidth READ borderWidth NOTIFY changed)
public:
    explicit VlStyleIndicator(VlStyle* style);
    QColor color() const;
    QColor borderColor() const;
    qreal size() const;
    qreal radius() const;
    qreal borderWidth() const;
signals:
    void changed();
private:
    const VlStyle* m_style;
};

/* VlStyle.track */
class VlStyleTrack : public QObject
{
    Q_OBJECT
    Q_PROPERTY(QColor color READ color NOTIFY changed)
    Q_PROPERTY(QColor fillColor READ fillColor NOTIFY changed)
    Q_PROPERTY(qreal thickness READ thickness NOTIFY changed)
    Q_PROPERTY(qreal radius READ radius NOTIFY changed)
public:
    explicit VlStyleTrack(VlStyle* style);
    QColor color() const;
    QColor fillColor() const;
    qreal thickness() const;
    qreal radius() const;
signals:
    void changed();
private:
    const VlStyle* m_style;
};

class VlStyle : public QObject
{
    Q_OBJECT
    Q_PROPERTY(int state READ state WRITE setState NOTIFY stateChanged)
    Q_PROPERTY(int revision READ revision NOTIFY revisionChanged)
    Q_PROPERTY(vlqt::VlStyle* source READ source WRITE setSource NOTIFY sourceChanged)
    Q_PROPERTY(vlqt::VlStyleFrame* frame READ frame CONSTANT)
    Q_PROPERTY(vlqt::VlStyleText* text READ text CONSTANT)
    Q_PROPERTY(vlqt::VlStyleIndicator* indicator READ indicator CONSTANT)
    Q_PROPERTY(vlqt::VlStyleTrack* track READ track CONSTANT)
    QML_ATTACHED(VlStyle)
public:
    /* Protocol field ids (protocol.h vlqt_style_field) for VlStyle.value() in QML: VlStyle.IndicatorRadius. */
    enum Field : quint16 {
        FrameColor = VLQT_STYLE_FIELD_FRAME_COLOR,
        BorderColor = VLQT_STYLE_FIELD_BORDER_COLOR,
        IndicatorColor = VLQT_STYLE_FIELD_INDICATOR_COLOR,
        TrackColor = VLQT_STYLE_FIELD_TRACK_COLOR,
        TrackFillColor = VLQT_STYLE_FIELD_TRACK_FILL_COLOR,
        FrameRadius = VLQT_STYLE_FIELD_FRAME_RADIUS,
        FrameBorderWidth = VLQT_STYLE_FIELD_FRAME_BORDER_WIDTH,
        FramePaddingX = VLQT_STYLE_FIELD_FRAME_PADDING_X,
        FramePaddingY = VLQT_STYLE_FIELD_FRAME_PADDING_Y,
        FrameMinWidth = VLQT_STYLE_FIELD_FRAME_MIN_WIDTH,
        FrameMinHeight = VLQT_STYLE_FIELD_FRAME_MIN_HEIGHT,
        IndicatorSize = VLQT_STYLE_FIELD_INDICATOR_SIZE,
        IndicatorRadius = VLQT_STYLE_FIELD_INDICATOR_RADIUS,
        IndicatorBorderWidth = VLQT_STYLE_FIELD_INDICATOR_BORDER_WIDTH,
        TrackThickness = VLQT_STYLE_FIELD_TRACK_THICKNESS,
        TrackRadius = VLQT_STYLE_FIELD_TRACK_RADIUS,
    };
    Q_ENUM(Field)

    /* Row of the table: one per field, in the order of s_fieldOfSlot (vl_style.cpp), colors first. */
    enum class Slot {
        FrameColor, BorderColor, IndicatorColor, TrackColor, TrackFillColor,
        FrameRadius, FrameBorderWidth, FramePaddingX, FramePaddingY, FrameMinWidth, FrameMinHeight,
        IndicatorSize, IndicatorRadius, IndicatorBorderWidth,
        TrackThickness, TrackRadius,
        Count
    };
    static constexpr int stateCount = VLQT_STYLE_STATE_CHECKED + 1; // NORMAL .. CHECKED

    explicit VlStyle(QObject* owner);
    static VlStyle* qmlAttachedProperties(QObject* owner);

    /* The slot of a protocol field id, nullopt = unknown field. valueTypeOf: the slot's fixed VLQT_VALUE_TYPE_*. */
    static std::optional<Slot> slotOf(quint16 field);
    static quint16 valueTypeOf(Slot slot);

    /* SET_STYLE (scene/commands.cpp): clear() and setCell() edit the table, commit() refreshes the groups and signals.
     * v must have the slot's value type (checked by the caller). */
    void clear();
    void setCell(Slot slot, int state, const Value& v);
    void commit();

    /* SET_TEXT_STYLES (scene/commands.cpp): rebuilds the font and color of the states in table.changed from their slots
     * (slots past the last state are ignored), then refreshes the text group. */
    void setTextStyles(const TextStyleTable& table);

    int state() const { return m_state; }
    void setState(int state);
    int revision() const { return m_revision; }
    VlStyle* source() const { return m_source; }
    void setSource(VlStyle* source);
    VlStyleFrame* frame() { return &m_frame; }
    VlStyleText* text() { return &m_text; }
    VlStyleIndicator* indicator() { return &m_indicator; }
    VlStyleTrack* track() { return &m_track; }

    Q_INVOKABLE int stateOf(bool enabled, bool pressed, bool hovered, bool checked) const;
    Q_INVOKABLE QVariant value(Field field, int state) const;
    Q_INVOKABLE QColor textColor(int state) const;

    /* Resolved values of the current state (read by the groups). */
    QColor color(Slot slot) const { return m_colors[size_t(slot)]; }
    qreal number(Slot slot) const { return m_numbers[size_t(slot)]; }
    const QFont& font() const { return m_font; }
    QColor currentTextColor() const { return m_textColor; }
    /* The font of one state (test hook vlqt_test_widget_font). */
    const QFont& fontOf(int state) const;

    /* Makes root a style scope that follows source: every unstyled VlStyle of an item under root, now or later, takes
     * source as its source (see the head comment). Qt GUI thread. */
    static void setScope(QQuickItem* root, VlStyle* source);

signals:
    void stateChanged();
    void revisionChanged();
    void sourceChanged();

private:
    void followSource(); // copies the table and the text styles of m_source
    void adoptScope();   // an unstyled VlStyle under a scope root takes the scope's style as its source
    struct Cell {
        bool set = false;
        float f[4] = {};  // color (rgba) or f32 (f[0])
    };
    const Cell* resolve(Slot slot, int state) const;
    QColor colorAt(Slot slot, int state) const;
    float numberAt(Slot slot, int state) const;
    void refresh(); // current-state values from the table and the text styles, signals per changed group

    std::array<std::array<Cell, stateCount>, size_t(Slot::Count)> m_cells;
    int m_state = 0;
    int m_revision = 0;
    bool m_dirty = false;
    std::array<QColor, size_t(Slot::Count)> m_colors{};
    std::array<qreal, size_t(Slot::Count)> m_numbers{};
    std::array<QFont, stateCount> m_fonts{};      // per state, from SET_TEXT_STYLES
    std::array<QColor, stateCount> m_textColors{}; // per state, transparent = unset
    QPointer<VlStyle> m_source;
    QPointer<VlStyle> m_scope; // set on the VlStyle of a scope root (setScope)
    QFont m_font;
    QColor m_textColor{Qt::transparent};
    VlStyleFrame m_frame;
    VlStyleText m_text;
    VlStyleIndicator m_indicator;
    VlStyleTrack m_track;
};

/* Registers VlStyle (uncreatable, attached only) as module "VLQt.Style" (C++ only, imported by the base style).
 * Once at app start. */
void registerStyleTypes();

} // namespace vlqt
