#include "elements/element_types.h"

namespace vlqt {

// The layout containers Frame, Pane, GroupBox, Page, ScrollView and SplitView (protocol.md "Layout containers").
//
// TODO: Implement the types with their QML elements, attachChild hooks and properties; until then each is a Group, so a CREATE works
// and the type-specific SETs fail with -6.

namespace {

TypeDef stub(quint16 id, const char* name)
{
    TypeDef t = groupType();
    t.id = id;
    t.name = name;
    return t;
}

} // namespace

TypeDef frameType()
{
    return stub(VLQT_ELEMENT_TYPE_FRAME, "FRAME");
}

TypeDef paneType()
{
    return stub(VLQT_ELEMENT_TYPE_PANE, "PANE");
}

TypeDef groupBoxType()
{
    return stub(VLQT_ELEMENT_TYPE_GROUP_BOX, "GROUP_BOX");
}

TypeDef pageType()
{
    return stub(VLQT_ELEMENT_TYPE_PAGE, "PAGE");
}

TypeDef scrollViewType()
{
    return stub(VLQT_ELEMENT_TYPE_SCROLL_VIEW, "SCROLL_VIEW");
}

TypeDef splitViewType()
{
    return stub(VLQT_ELEMENT_TYPE_SPLIT_VIEW, "SPLIT_VIEW");
}

} // namespace vlqt
