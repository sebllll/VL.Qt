// Private Qt API: QQuickRectangle, QQuickText (typed color setters); check on Qt updates (list: elements/elements.h).
#include "elements/element_types.h"
#include "elements/type_system_dialogs.h"
#include "elements/type_table_view.h"
#include "elements/type_views.h"
#include "elements/type_tree_view.h"

#include <QtCore/QRectF>
#include <QtQuick/QQuickItem>

#include <unordered_map>

namespace vlqt {

// ---------------------------------------------------------------------------------------------
// Generic setters for QML properties (resolved QMetaProperty).

bool setQmlBool(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    return writeQml(n.item, rp, v.b, err);
}

bool setQmlReal(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    return writeQml(n.item, rp, qreal(v.f[0]), err);
}

bool setQmlRect(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    return writeQml(n.item, rp, QRectF(v.f[0], v.f[1], v.f[2], v.f[3]), err);
}

bool setQmlInt(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    return writeQml(n.item, rp, int(v.i), err);
}

bool setQmlString(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    return writeQml(n.item, rp, toQString(v), err);
}

namespace {

// ---------------------------------------------------------------------------------------------
// Type table: one entry per element type, defined in its type file. A new type or property is an entry, no new export.

const std::unordered_map<quint16, TypeDef>& typeTable()
{
    static const std::unordered_map<quint16, TypeDef> t = {
        {VLQT_ELEMENT_TYPE_GROUP, groupType()},
        {VLQT_ELEMENT_TYPE_RECTANGLE, rectangleType()},
        {VLQT_ELEMENT_TYPE_TEXT, textType()},
        {VLQT_ELEMENT_TYPE_IMAGE, imageType()},
        {VLQT_ELEMENT_TYPE_ROW, rowType()},
        {VLQT_ELEMENT_TYPE_COLUMN, columnType()},
        {VLQT_ELEMENT_TYPE_GRID, gridType()},
        {VLQT_ELEMENT_TYPE_FLOW, flowType()},
        {VLQT_ELEMENT_TYPE_VIDEO, videoType()},
        {VLQT_ELEMENT_TYPE_BUTTON, buttonType()},
        {VLQT_ELEMENT_TYPE_ROUND_BUTTON, roundButtonType()},
        {VLQT_ELEMENT_TYPE_TOOL_BUTTON, toolButtonType()},
        {VLQT_ELEMENT_TYPE_RADIO_BUTTON, radioButtonType()},
        {VLQT_ELEMENT_TYPE_DELAY_BUTTON, delayButtonType()},
        {VLQT_ELEMENT_TYPE_SPIN_BOX, spinBoxType()},
        {VLQT_ELEMENT_TYPE_CHECK_BOX, checkBoxType()},
        {VLQT_ELEMENT_TYPE_SWITCH, switchType()},
        {VLQT_ELEMENT_TYPE_SLIDER, sliderType()},
        {VLQT_ELEMENT_TYPE_TEXT_FIELD, textFieldType()},
        {VLQT_ELEMENT_TYPE_TEXT_AREA, textAreaType()},
        {VLQT_ELEMENT_TYPE_COMBO_BOX, comboBoxType()},
        {VLQT_ELEMENT_TYPE_DIAL, dialType()},
        {VLQT_ELEMENT_TYPE_RANGE_SLIDER, rangeSliderType()},
        {VLQT_ELEMENT_TYPE_TUMBLER, tumblerType()},
        {VLQT_ELEMENT_TYPE_PROGRESS_BAR, progressBarType()},
        {VLQT_ELEMENT_TYPE_BUSY_INDICATOR, busyIndicatorType()},
        {VLQT_ELEMENT_TYPE_PAGE_INDICATOR, pageIndicatorType()},
        {VLQT_ELEMENT_TYPE_TAB_BAR, tabBarType()},
        {VLQT_ELEMENT_TYPE_TAB_BUTTON, tabButtonType()},
        {VLQT_ELEMENT_TYPE_SWIPE_VIEW, swipeViewType()},
        {VLQT_ELEMENT_TYPE_STACK_VIEW, stackViewType()},
        {VLQT_ELEMENT_TYPE_DRAWER, drawerType()},
        {VLQT_ELEMENT_TYPE_POPUP, popupType()},
        {VLQT_ELEMENT_TYPE_DIALOG, dialogType()},
        {VLQT_ELEMENT_TYPE_FRAME, frameType()},
        {VLQT_ELEMENT_TYPE_PANE, paneType()},
        {VLQT_ELEMENT_TYPE_GROUP_BOX, groupBoxType()},
        {VLQT_ELEMENT_TYPE_PAGE, pageType()},
        {VLQT_ELEMENT_TYPE_SCROLL_VIEW, scrollViewType()},
        {VLQT_ELEMENT_TYPE_SPLIT_VIEW, splitViewType()},
        {VLQT_ELEMENT_TYPE_MENU, menuType()},
        {VLQT_ELEMENT_TYPE_MENU_ITEM, menuItemType()},
        {VLQT_ELEMENT_TYPE_MENU_BAR, menuBarType()},
        {VLQT_ELEMENT_TYPE_MENU_SEPARATOR, menuSeparatorType()},
        {VLQT_ELEMENT_TYPE_TOOL_SEPARATOR, toolSeparatorType()},
        {VLQT_ELEMENT_TYPE_SHADER, shaderType()},
        {VLQT_ELEMENT_TYPE_QML, qmlType()},
        {VLQT_ELEMENT_TYPE_SHAPE, shapeType()},
        {VLQT_ELEMENT_TYPE_RICH_TEXT, richTextType()},
        {VLQT_ELEMENT_TYPE_FILE_DIALOG, fileDialogType()},
        {VLQT_ELEMENT_TYPE_FOLDER_DIALOG, folderDialogType()},
        {VLQT_ELEMENT_TYPE_COLOR_DIALOG, colorDialogType()},
        {VLQT_ELEMENT_TYPE_FONT_DIALOG, fontDialogType()},
        {VLQT_ELEMENT_TYPE_MESSAGE_DIALOG, messageDialogType()},
        {VLQT_ELEMENT_TYPE_LIST_VIEW, listViewType()},
        {VLQT_ELEMENT_TYPE_GRID_VIEW, gridViewType()},
        {VLQT_ELEMENT_TYPE_TREE_VIEW, treeViewType()},
        {VLQT_ELEMENT_TYPE_TABLE_VIEW, tableViewType()},
        {VLQT_ELEMENT_TYPE_HORIZONTAL_HEADER_VIEW, horizontalHeaderViewType()},
        {VLQT_ELEMENT_TYPE_VERTICAL_HEADER_VIEW, verticalHeaderViewType()},
        {VLQT_ELEMENT_TYPE_ITEM_DELEGATE, itemDelegateType()},
        {VLQT_ELEMENT_TYPE_CHECK_DELEGATE, checkDelegateType()},
        {VLQT_ELEMENT_TYPE_RADIO_DELEGATE, radioDelegateType()},
        {VLQT_ELEMENT_TYPE_SWITCH_DELEGATE, switchDelegateType()},
        {VLQT_ELEMENT_TYPE_SWIPE_DELEGATE, swipeDelegateType()},
    };
    return t;
}

} // namespace

const TypeDef* findType(quint16 type)
{
    const auto& t = typeTable();
    auto it = t.find(type);
    return it != t.end() ? &it->second : nullptr;
}

QObject* styleOwnerOf(const ElementEntry& n)
{
    return n.def->styleOwner ? n.def->styleOwner(n) : static_cast<QObject*>(n.item);
}

QQuickItem* inputItemOf(const ElementEntry& n)
{
    return n.def->inputItem ? n.def->inputItem(n) : n.item;
}

bool writeQml(QQuickItem* item, const ResolvedProp& rp, const QVariant& v, std::string& err)
{
    if (!rp.prop.write(item, v)) {
        err = std::string("writing QML property '") + rp.def->qmlName + "' failed";
        return false;
    }
    return true;
}

} // namespace vlqt
