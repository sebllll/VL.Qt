#include "elements/element_types.h"
#include "elements/geometry.h"
#include "resources/qt_image_item.h"

#include <QtCore/QMetaObject>
#include <QtCore/QVariant>
#include <QtQml/QJSValue>
#include <QtQuick/QQuickItem>

#include <algorithm>

namespace vlqt {

namespace {

// ---------------------------------------------------------------------------------------------
// Button (QtQuick.Controls, first Controls element). Base style VLQt (style/VLQt/Button.qml), values from
// SET_STYLE (style/vl_style.h); style picked once at startup (app/app.cpp). Clicks are
// Qt's clicked signal (release over the button; autoRepeat repeats it while held; disabled = none), counted in
// vlqtClicks and sent as EVENT_CLICK by the poll for every bound Button (input handlers report their own clicks)
// (Elements::takeClicks). AUTO_SIZE on (default): implicit size from text + padding, else the SIZE.

constexpr const char* kButtonQml = "qrc:/vlqt/qml/elements/ButtonElement.qml";

std::vector<PropDef> buttonProps()
{
    return {
        {VLQT_PROPERTY_TEXT, VLQT_VALUE_TYPE_STRING, setQmlString, "text"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
        {VLQT_PROPERTY_AUTO_REPEAT, VLQT_VALUE_TYPE_BOOL, setQmlBool, "autoRepeat"},
    };
}

// RoundButton and ToolButton: the same properties and clicks as Button, only the style differs (style/VLQt/RoundButton.qml,
// ToolButton.qml).
constexpr const char* kRoundButtonQml = "qrc:/vlqt/qml/elements/RoundButtonElement.qml";
constexpr const char* kToolButtonQml = "qrc:/vlqt/qml/elements/ToolButtonElement.qml";

// RadioButton: not autoExclusive and not checkable by the user. A click is only EVENT_CLICK (vlqtClicks like Button); the
// checked state comes from SET VALUE (bool), the group is decided in C# (a Value channel in the patch).

constexpr const char* kRadioButtonQml = "qrc:/vlqt/qml/elements/RadioButtonElement.qml";

std::vector<PropDef> radioButtonProps()
{
    return {
        {VLQT_PROPERTY_TEXT, VLQT_VALUE_TYPE_STRING, setQmlString, "text"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
        {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_BOOL, setQmlBool, "checked"},
    };
}

// Delegates: ItemDelegate, CheckDelegate, RadioDelegate, SwitchDelegate and SwipeDelegate, the rows of a list that also work alone (docs/design/item-views.md).
// Text, ENABLED and HIGHLIGHTED are QML properties; VALUE (checked) of the last three like CheckBox/Switch (toggled = user only, EVENT_VALUE) and
// RadioButton (not autoExclusive, a click is EVENT_CLICK, the group is decided in C#); ItemDelegate clicks like Button. The icon is IMAGE, an image
// resource drawn by a QtImageItem that the setter makes on the first icon and puts into the style's `vlqtIconHost` (style/VLQt/DelegateContent.qml);
// 0 hides it. The style draws HIGHLIGHTED as a tint (DelegateBackground.qml).
// SwipeDelegate: LEFT_ACTION / RIGHT_ACTION are the labels of the actions behind the row (empty = no action, that side cannot be swiped),
// SWIPE_BEHAVIOR what it does when a swipe completes, CLOSE a counter that closes it; a completed swipe is EVENT_LEFT_ACTION or
// EVENT_RIGHT_ACTION (vlqtLeft / vlqtRight, Elements::takeSwipeActions), the position EVENT_VALUE f32.

constexpr const char* kItemDelegateQml = "qrc:/vlqt/qml/elements/ItemDelegateElement.qml";
constexpr const char* kCheckDelegateQml = "qrc:/vlqt/qml/elements/CheckDelegateElement.qml";
constexpr const char* kRadioDelegateQml = "qrc:/vlqt/qml/elements/RadioDelegateElement.qml";
constexpr const char* kSwitchDelegateQml = "qrc:/vlqt/qml/elements/SwitchDelegateElement.qml";
constexpr const char* kSwipeDelegateQml = "qrc:/vlqt/qml/elements/SwipeDelegateElement.qml";

bool setDelegateIcon(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    auto* host = n.item->findChild<QQuickItem*>(QStringLiteral("vlqtIconHost"));
    if (!host) {
        err = "the delegate's style has no icon host";
        return false;
    }
    auto* icon = host->findChild<QtImageItem*>(QString(), Qt::FindDirectChildrenOnly);
    if (!icon) {
        if (v.u == 0)
            return true;
        icon = new QtImageItem(host);
        icon->setFillMode(VLQT_FILL_MODE_FIT);
        const auto fit = [host, icon] { icon->setSize(host->size()); };
        QObject::connect(host, &QQuickItem::widthChanged, icon, fit);
        QObject::connect(host, &QQuickItem::heightChanged, icon, fit);
        fit();
    }
    if (!icon->setResource(v.u, err))
        return false;
    host->setVisible(v.u != 0);
    return true;
}

std::vector<PropDef> delegateProps(bool checked)
{
    std::vector<PropDef> p = {
        {VLQT_PROPERTY_TEXT, VLQT_VALUE_TYPE_STRING, setQmlString, "text"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
        {VLQT_PROPERTY_IMAGE, VLQT_VALUE_TYPE_U64, setDelegateIcon, nullptr},
        {VLQT_PROPERTY_HIGHLIGHTED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "highlighted"},
    };
    if (checked)
        p.push_back({VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_BOOL, setQmlBool, "checked"});
    return p;
}

std::vector<PropDef> swipeDelegateProps()
{
    std::vector<PropDef> p = delegateProps(false);
    p.push_back({VLQT_PROPERTY_LEFT_ACTION, VLQT_VALUE_TYPE_STRING, setQmlString, "leftAction"});
    p.push_back({VLQT_PROPERTY_RIGHT_ACTION, VLQT_VALUE_TYPE_STRING, setQmlString, "rightAction"});
    p.push_back({VLQT_PROPERTY_SWIPE_BEHAVIOR, VLQT_VALUE_TYPE_I32, setQmlInt, "swipeBehavior"});
    p.push_back({VLQT_PROPERTY_CLOSE, VLQT_VALUE_TYPE_I32, setQmlInt, "closeCounter"});
    return p;
}

// DelayButton: not checkable. activated (the hold reached progress 1) = EVENT_CLICK, once per hold; progress goes out
// as EVENT_VALUE f32 0..1 through the user-value channel (see "Value inputs" below), also while it runs back after the
// release. DELAY is seconds, Qt's delay is milliseconds (Qt default 300 = 0.3 s).

constexpr const char* kDelayButtonQml = "qrc:/vlqt/qml/elements/DelayButtonElement.qml";

bool setDelayButtonDelay(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    return writeQml(n.item, rp, qRound(qreal(v.f[0]) * 1000.0), err);
}

std::vector<PropDef> delayButtonProps()
{
    return {
        {VLQT_PROPERTY_TEXT, VLQT_VALUE_TYPE_STRING, setQmlString, "text"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
        {VLQT_PROPERTY_DELAY, VLQT_VALUE_TYPE_F32, setDelayButtonDelay, "delay"},
    };
}

// ---------------------------------------------------------------------------------------------
// Value inputs (SpinBox; CheckBox, Switch, Slider, TextField; DelayButton: its progress, every change; the input widgets
// further down; PageIndicator: a tap on a dot). Generic
// user-value channel: the element's QML (qml/elements/*Element.qml) declares
//   property int vlqtUserCount   user changes since the last poll (reset to 0 by Elements::takeUserValue)
//   property <T> vlqtUserValue   value of the last user change, T = int | real | bool | string | vector2d (= EVENT_VALUE value type)
// and sets both in the handler of the control's user-only signal (SpinBox valueModified, CheckBox/Switch toggled,
// Slider moved, TextField editingFinished with changed text). SET VALUE from C# never fires these signals (no echo), and the value is
// captured when the signal fires: a later SET VALUE with a stale value cannot hide it from the poll. The poll sends
// EVENT_VALUE for every bound item of such a type (scene/measure.cpp collectMeasurements), independent of input handlers.
//
// SpinBox: full int range instead of Qt's 0..99, editable and wheel on; text <-> value locale-free (plain digits,
// optional '-', no group separators, like vvvv's IOBoxes), the validator too (locale C). Qt commits a typed value on
// Enter or focus loss (valueModified); +/-, arrow keys and wheel commit at once. Qt clamps the value to [from, to]
// without a signal (C# clamps its own copy). AUTO_SIZE on (default): implicit size, else the SIZE.

constexpr const char* kSpinBoxQml = "qrc:/vlqt/qml/elements/SpinBoxElement.qml";

std::vector<PropDef> spinBoxProps()
{
    return {
        {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_I32, setQmlInt, "value"},
        {VLQT_PROPERTY_MINIMUM, VLQT_VALUE_TYPE_I32, setQmlInt, "from"},
        {VLQT_PROPERTY_MAXIMUM, VLQT_VALUE_TYPE_I32, setQmlInt, "to"},
        {VLQT_PROPERTY_STEP, VLQT_VALUE_TYPE_I32, setQmlInt, "stepSize"},
        {VLQT_PROPERTY_EDITABLE, VLQT_VALUE_TYPE_BOOL, setQmlBool, "editable"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
    };
}

// CheckBox and Switch: two vvvv nodes, two types with the same properties. No text (labels are separate Text
// elements): spacing 0, so the implicit size is the indicator + style padding (style VLQt: INDICATOR_SIZE + padding, Switch lane 2 x size) and the
// indicator is centred in a larger SIZE. toggled = user only (click, Space); SET VALUE (checked) never fires it.
// Tristate and dragging the Switch handle are not exposed; a drag that flips the Switch also sends toggled.

constexpr const char* kCheckBoxQml = "qrc:/vlqt/qml/elements/CheckBoxElement.qml";
constexpr const char* kSwitchQml = "qrc:/vlqt/qml/elements/SwitchElement.qml";

std::vector<PropDef> toggleProps()
{
    return {
        {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_BOOL, setQmlBool, "checked"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
    };
}

// Slider: f32 value, Qt defaults 0..1, step 0 (continuous). moved = user only (press/drag, arrow keys, wheel;
// live, so every drag step), SET VALUE/MINIMUM/MAXIMUM never fire it (also not Qt's clamp). Several moves between two
// polls give one EVENT_VALUE with the last value. snapMode SnapAlways: with STEP > 0 a drag lands on from + k * step like
// keys and wheel; STEP 0 stays continuous. Wheel on (like SpinBox). ORIENTATION Qt::Horizontal 1 | Qt::Vertical 2.

constexpr const char* kSliderQml = "qrc:/vlqt/qml/elements/SliderElement.qml";

std::vector<PropDef> sliderProps()
{
    return {
        {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_F32, setQmlReal, "value"},
        {VLQT_PROPERTY_MINIMUM, VLQT_VALUE_TYPE_F32, setQmlReal, "from"},
        {VLQT_PROPERTY_MAXIMUM, VLQT_VALUE_TYPE_F32, setQmlReal, "to"},
        {VLQT_PROPERTY_STEP, VLQT_VALUE_TYPE_F32, setQmlReal, "stepSize"},
        {VLQT_PROPERTY_ORIENTATION, VLQT_VALUE_TYPE_I32, setQmlEnum<Qt::Horizontal, Qt::Vertical>, "orientation"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
    };
}

// TextField: single line, string value. Commit on Enter or focus loss (editingFinished), but only if the text
// differs from the last set or committed one (vlqtCommitted): a focus loss or Enter without an edit is no user change
// and would otherwise echo the value C# set (no echo, like SpinBox). SET VALUE writes text and vlqtCommitted together,
// so a SET while the user types replaces the edit and counts as the new reference. EDITABLE = !readOnly.

constexpr const char* kTextFieldQml = "qrc:/vlqt/qml/elements/TextFieldElement.qml";

// SET VALUE of TextField: text + vlqtCommitted (by name; only on SET, not per frame).
bool setTextFieldValue(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    const QString s = toQString(v);
    if (!writeQml(n.item, rp, s, err))
        return false;
    n.item->setProperty("vlqtCommitted", s);
    return true;
}

bool setQmlBoolNot(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    return writeQml(n.item, rp, !v.b, err);
}

std::vector<PropDef> textFieldProps()
{
    return {
        {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_STRING, setTextFieldValue, "text"},
        {VLQT_PROPERTY_PLACEHOLDER, VLQT_VALUE_TYPE_STRING, setQmlString, "placeholderText"},
        {VLQT_PROPERTY_EDITABLE, VLQT_VALUE_TYPE_BOOL, setQmlBoolNot, "readOnly"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
    };
}

// The input widgets TextArea, ComboBox, Dial, RangeSlider and Tumbler (protocol.md "Input widgets").
//
// TextArea: a ScrollView with the TextArea inside (qml/elements/TextAreaElement.qml): the text scrolls inside SIZE (scroll
// bars on overflow), AUTO_SIZE on gives width and height from the text (the width capped, see the QML). Same commit rule
// and no-echo bookkeeping as TextField (vlqtCommitted), but on focus loss only: Enter starts a new line. WRAP = wrap at
// word boundaries or anywhere (TextEdit.Wrap), false = NoWrap (the text scrolls sideways).
//
// ComboBox, Tumbler: the model is ITEMS (SET with a LIST of STRING, decoded by Scene::opSet into Value::strings), the
// current index is VALUE (i32, -1 = nothing). Qt resets the index when the model changes, so C# resends VALUE after every
// ITEMS and QtNative does not try to keep it. ComboBox is not editable and reports `activated` (a choice in the popup,
// the current entry included); Tumbler reports a change of currentIndex made by the user (see TumblerElement.qml). Tumbler
// WRAP and VISIBLE_ITEM_COUNT are set by the element at creation (wrap true, 5 rows): Qt's own defaults depend on the
// number of items and are 3 rows.
//
// Dial: like Slider (f32 VALUE, MINIMUM, MAXIMUM, STEP), `moved` is the user signal; WRAP past the maximum (Qt default
// false), INPUT_MODE = QQuickDial::InputMode (0 circular, 1 horizontal, 2 vertical).
//
// RangeSlider: VALUE is vec2 (first, second), set with Qt's setValues (ordered first, the order of the two does not matter;
// Qt clamps them to the bounds); the user value is the pair after a `moved` of either handle (EVENT_VALUE vec2, a QML vector2d).

constexpr const char* kTextAreaQml = "qrc:/vlqt/qml/elements/TextAreaElement.qml";
constexpr const char* kComboBoxQml = "qrc:/vlqt/qml/elements/ComboBoxElement.qml";
constexpr const char* kDialQml = "qrc:/vlqt/qml/elements/DialElement.qml";
constexpr const char* kRangeSliderQml = "qrc:/vlqt/qml/elements/RangeSliderElement.qml";
constexpr const char* kTumblerQml = "qrc:/vlqt/qml/elements/TumblerElement.qml";
constexpr const char* kProgressBarQml = "qrc:/vlqt/qml/elements/ProgressBarElement.qml";
constexpr const char* kBusyIndicatorQml = "qrc:/vlqt/qml/elements/BusyIndicatorElement.qml";
constexpr const char* kPageIndicatorQml = "qrc:/vlqt/qml/elements/PageIndicatorElement.qml";

// SET ITEMS: the model of ComboBox and Tumbler as a string list.
bool setItems(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    return writeQml(n.item, rp, v.strings, err);
}

bool setVisibleItemCount(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    if (v.i < 1) {
        err = "visible item count must be at least 1";
        return false;
    }
    return writeQml(n.item, rp, int(v.i), err);
}

// SET VALUE of RangeSlider: both values at once (QQuickRangeSlider::setValues, no QML property). Qt does not swap a pair with
// first > second (both handles end at the smaller one), so the pair is ordered here: the order of the two does not matter.
bool setRangeSliderValues(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string& err)
{
    const qreal first = std::min(v.f[0], v.f[1]);
    const qreal second = std::max(v.f[0], v.f[1]);
    if (!QMetaObject::invokeMethod(n.item, "setValues", Q_ARG(qreal, first), Q_ARG(qreal, second))) {
        err = "RangeSlider.setValues failed";
        return false;
    }
    return true;
}

std::vector<PropDef> textAreaProps()
{
    return {
        {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_STRING, setTextFieldValue, "text"},
        {VLQT_PROPERTY_PLACEHOLDER, VLQT_VALUE_TYPE_STRING, setQmlString, "placeholderText"},
        {VLQT_PROPERTY_EDITABLE, VLQT_VALUE_TYPE_BOOL, setQmlBoolNot, "readOnly"},
        {VLQT_PROPERTY_WRAP, VLQT_VALUE_TYPE_BOOL, setQmlBool, "wrap"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
    };
}

std::vector<PropDef> comboBoxProps()
{
    return {
        {VLQT_PROPERTY_ITEMS, VLQT_VALUE_TYPE_LIST, setItems, "model"},
        {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_I32, setQmlInt, "currentIndex"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
    };
}

std::vector<PropDef> tumblerProps()
{
    return {
        {VLQT_PROPERTY_ITEMS, VLQT_VALUE_TYPE_LIST, setItems, "model"},
        {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_I32, setQmlInt, "currentIndex"},
        {VLQT_PROPERTY_VISIBLE_ITEM_COUNT, VLQT_VALUE_TYPE_I32, setVisibleItemCount, "visibleItemCount"},
        {VLQT_PROPERTY_WRAP, VLQT_VALUE_TYPE_BOOL, setQmlBool, "wrap"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
    };
}

std::vector<PropDef> dialProps()
{
    return {
        {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_F32, setQmlReal, "value"},
        {VLQT_PROPERTY_MINIMUM, VLQT_VALUE_TYPE_F32, setQmlReal, "from"},
        {VLQT_PROPERTY_MAXIMUM, VLQT_VALUE_TYPE_F32, setQmlReal, "to"},
        {VLQT_PROPERTY_STEP, VLQT_VALUE_TYPE_F32, setQmlReal, "stepSize"},
        {VLQT_PROPERTY_WRAP, VLQT_VALUE_TYPE_BOOL, setQmlBool, "wrap"},
        {VLQT_PROPERTY_INPUT_MODE, VLQT_VALUE_TYPE_I32, setQmlEnum<0, 1, 2>, "inputMode"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
    };
}

std::vector<PropDef> rangeSliderProps()
{
    return {
        {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_VEC2, setRangeSliderValues, nullptr},
        {VLQT_PROPERTY_MINIMUM, VLQT_VALUE_TYPE_F32, setQmlReal, "from"},
        {VLQT_PROPERTY_MAXIMUM, VLQT_VALUE_TYPE_F32, setQmlReal, "to"},
        {VLQT_PROPERTY_STEP, VLQT_VALUE_TYPE_F32, setQmlReal, "stepSize"},
        {VLQT_PROPERTY_ORIENTATION, VLQT_VALUE_TYPE_I32, setQmlEnum<Qt::Horizontal, Qt::Vertical>, "orientation"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
    };
}

// The indicators ProgressBar, BusyIndicator and PageIndicator (protocol.md "Indicators").
//
// ProgressBar and BusyIndicator only display: no events, no vlqtUser* channel. ProgressBar VALUE, MINIMUM (from) and MAXIMUM
// (to) are f32 like Slider's, INDETERMINATE swaps the fill for a moving segment. BusyIndicator RUNNING off hides it; the item
// keeps its size.
//
// PageIndicator: COUNT dots, VALUE the current one (i32, kept as vlqtIndex; the element derives currentIndex from it, clamped
// to the dots, -1 without dots, no event for the clamp). Qt's `interactive` is not used (it moves currentIndex without a
// signal): INTERACTIVE sets vlqtInteractive and the element handles the tap on a dot itself (PageIndicatorElement.qml),
// reporting its index as the user value. COUNT, VALUE and INTERACTIVE never echo.

// SET COUNT of PageIndicator: the number of dots, not negative.
bool setPageCount(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    if (v.i < 0) {
        err = "page count must not be negative";
        return false;
    }
    return writeQml(n.item, rp, int(v.i), err);
}

std::vector<PropDef> progressBarProps()
{
    return {
        {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_F32, setQmlReal, "value"},
        {VLQT_PROPERTY_MINIMUM, VLQT_VALUE_TYPE_F32, setQmlReal, "from"},
        {VLQT_PROPERTY_MAXIMUM, VLQT_VALUE_TYPE_F32, setQmlReal, "to"},
        {VLQT_PROPERTY_INDETERMINATE, VLQT_VALUE_TYPE_BOOL, setQmlBool, "indeterminate"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
    };
}

std::vector<PropDef> busyIndicatorProps()
{
    return {
        {VLQT_PROPERTY_RUNNING, VLQT_VALUE_TYPE_BOOL, setQmlBool, "running"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
    };
}

std::vector<PropDef> pageIndicatorProps()
{
    return {
        {VLQT_PROPERTY_COUNT, VLQT_VALUE_TYPE_I32, setPageCount, "count"},
        {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_I32, setQmlInt, "vlqtIndex"},
        {VLQT_PROPERTY_INTERACTIVE, VLQT_VALUE_TYPE_BOOL, setQmlBool, "vlqtInteractive"},
        {VLQT_PROPERTY_ENABLED, VLQT_VALUE_TYPE_BOOL, setQmlBool, "enabled"},
    };
}

// What the Controls share: the implicit size (text + style padding) and SET_STYLE.
TypeDef control(quint16 id, const char* name, const char* qml, std::vector<PropDef> props)
{
    TypeDef t{id, name, qml, std::move(props)};
    t.autoSize = AutoSize::Always;
    t.styled = true;
    return t;
}

} // namespace

TypeDef buttonType()
{
    return control(VLQT_ELEMENT_TYPE_BUTTON, "BUTTON", kButtonQml, buttonProps());
}

TypeDef roundButtonType()
{
    return control(VLQT_ELEMENT_TYPE_ROUND_BUTTON, "ROUND_BUTTON", kRoundButtonQml, buttonProps());
}

TypeDef toolButtonType()
{
    return control(VLQT_ELEMENT_TYPE_TOOL_BUTTON, "TOOL_BUTTON", kToolButtonQml, buttonProps());
}

TypeDef radioButtonType()
{
    return control(VLQT_ELEMENT_TYPE_RADIO_BUTTON, "RADIO_BUTTON", kRadioButtonQml, radioButtonProps());
}

TypeDef itemDelegateType()
{
    return control(VLQT_ELEMENT_TYPE_ITEM_DELEGATE, "ITEM_DELEGATE", kItemDelegateQml, delegateProps(false));
}

TypeDef checkDelegateType()
{
    return control(VLQT_ELEMENT_TYPE_CHECK_DELEGATE, "CHECK_DELEGATE", kCheckDelegateQml, delegateProps(true));
}

TypeDef radioDelegateType()
{
    return control(VLQT_ELEMENT_TYPE_RADIO_DELEGATE, "RADIO_DELEGATE", kRadioDelegateQml, delegateProps(true));
}

TypeDef switchDelegateType()
{
    return control(VLQT_ELEMENT_TYPE_SWITCH_DELEGATE, "SWITCH_DELEGATE", kSwitchDelegateQml, delegateProps(true));
}

TypeDef swipeDelegateType()
{
    return control(VLQT_ELEMENT_TYPE_SWIPE_DELEGATE, "SWIPE_DELEGATE", kSwipeDelegateQml, swipeDelegateProps());
}

TypeDef delayButtonType()
{
    return control(VLQT_ELEMENT_TYPE_DELAY_BUTTON, "DELAY_BUTTON", kDelayButtonQml, delayButtonProps());
}

TypeDef spinBoxType()
{
    return control(VLQT_ELEMENT_TYPE_SPIN_BOX, "SPIN_BOX", kSpinBoxQml, spinBoxProps());
}

TypeDef checkBoxType()
{
    return control(VLQT_ELEMENT_TYPE_CHECK_BOX, "CHECK_BOX", kCheckBoxQml, toggleProps());
}

TypeDef switchType()
{
    return control(VLQT_ELEMENT_TYPE_SWITCH, "SWITCH", kSwitchQml, toggleProps());
}

TypeDef sliderType()
{
    return control(VLQT_ELEMENT_TYPE_SLIDER, "SLIDER", kSliderQml, sliderProps());
}

TypeDef textFieldType()
{
    return control(VLQT_ELEMENT_TYPE_TEXT_FIELD, "TEXT_FIELD", kTextFieldQml, textFieldProps());
}

TypeDef textAreaType()
{
    return control(VLQT_ELEMENT_TYPE_TEXT_AREA, "TEXT_AREA", kTextAreaQml, textAreaProps());
}

TypeDef comboBoxType()
{
    return control(VLQT_ELEMENT_TYPE_COMBO_BOX, "COMBO_BOX", kComboBoxQml, comboBoxProps());
}

TypeDef dialType()
{
    return control(VLQT_ELEMENT_TYPE_DIAL, "DIAL", kDialQml, dialProps());
}

TypeDef rangeSliderType()
{
    return control(VLQT_ELEMENT_TYPE_RANGE_SLIDER, "RANGE_SLIDER", kRangeSliderQml, rangeSliderProps());
}

TypeDef tumblerType()
{
    return control(VLQT_ELEMENT_TYPE_TUMBLER, "TUMBLER", kTumblerQml, tumblerProps());
}

TypeDef progressBarType()
{
    return control(VLQT_ELEMENT_TYPE_PROGRESS_BAR, "PROGRESS_BAR", kProgressBarQml, progressBarProps());
}

TypeDef busyIndicatorType()
{
    return control(VLQT_ELEMENT_TYPE_BUSY_INDICATOR, "BUSY_INDICATOR", kBusyIndicatorQml, busyIndicatorProps());
}

TypeDef pageIndicatorType()
{
    return control(VLQT_ELEMENT_TYPE_PAGE_INDICATOR, "PAGE_INDICATOR", kPageIndicatorQml, pageIndicatorProps());
}

// Esc: back to the last set or committed value, without a user signal (see "Value inputs" above). The focus loss that
// follows finds nothing changed, so no EVENT_VALUE. Only these two inputs: Esc is not a window-wide rule.
bool discardEdit(QQuickItem* owner)
{
    if (owner->inherits("QQuickTextField")) {
        const QVariant committed = owner->property("vlqtCommitted");
        if (committed.isValid() && owner->property("text").toString() != committed.toString())
            owner->setProperty("text", committed);
        return true;
    }
    if (owner->inherits("QQuickSpinBox")) {
        // The typed text lives in contentItem (and displayText follows it); the focus loss would parse and commit
        // it (valueModified). Show the value again, formatted by the control's own textFromValue: a C++ write keeps
        // the style's binding text: control.displayText, and the value is unchanged, so no valueModified.
        auto* content = owner->property("contentItem").value<QQuickItem*>();
        if (!content)
            return true;
        const int value = owner->property("value").toInt();
        QString shown = QString::number(value);
        QJSValue fn = owner->property("textFromValue").value<QJSValue>();
        if (fn.isCallable()) {
            const QJSValue r = fn.call({QJSValue(value)});
            if (!r.isError())
                shown = r.toString();
        }
        if (content->property("text").toString() != shown)
            content->setProperty("text", shown);
        return true;
    }
    return false;
}

} // namespace vlqt
