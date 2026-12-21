#include "elements/type_system_dialogs.h"
#include "elements/text_style.h"
#include "style/vl_style.h"

#include <QtQuickDialogs2QuickImpl/private/qquickcolordialogimpl_p.h>
#include <QtQuickDialogs2QuickImpl/private/qquickfontdialogimpl_p.h>
#include <QtQuickDialogs2QuickImpl/private/qquickmessagedialogimpl_p.h>
#include <QtQuickDialogs2QuickImpl/private/qquickplatformcolordialog_p.h>
#include <QtQuickDialogs2QuickImpl/private/qquickplatformfontdialog_p.h>
#include <QtQuickDialogs2QuickImpl/private/qquickplatformmessagedialog_p.h>

#include <QtCore/QCoreApplication>
#include <QtCore/QDeadlineTimer>
#include <QtCore/QDir>
#include <QtCore/QPointer>
#include <QtCore/QTimer>
#include <QtCore/QUrl>
#include <QtGui/QFont>
#include <QtQuick/QQuickItem>

#include <string>
#include <utility>
#include <vector>

#ifdef Q_OS_WIN
#include <windows.h>
#endif

namespace vlqt {

// The system dialogs FileDialog, FolderDialog, ColorDialog, FontDialog and MessageDialog (protocol.md "System dialogs"): the dialogs of Qt Quick
// Dialogs (QtQuick.Dialogs, Qt6::QuickDialogs2). Qt shows the platform's own dialog where its platform theme has one and its own Qt Quick dialog in
// the window's overlay otherwise; QtNative does not tell them apart.
//
// Each element is an empty host item without a size (qml/elements/<Name>Element.qml on SystemDialogBase.qml) that owns the QML dialog. The dialog is
// opened with open() and never with exec(): a native dialog on Windows runs in a thread of its own and leaves the render loop alone. SET VALUE opens
// and closes it and never echoes. What the user's close leaves for the poll (selection, EVENT_DIALOG records, EVENT_VALUE false) is described in
// SystemDialogBase.qml and read by scene/measure.cpp (Elements::takeSelection, takeDialogRecords, takeUserValue). A system dialog has no children.
//
// Windows, FileDialog and FolderDialog (the platform's own dialogs): Qt's helper (qwindowsdialoghelpers.cpp) starts the dialog thread from a
// zero timer after open(), and its hide() clears the native dialog without stopping that timer; a close() before the timer ran made the
// thread start on a null dialog and killed the process. So a close waits until the dialog window (the Win32 dialog class) is visible: setOpen
// notes the dialog windows of the process before the open, pollSystemDialog (each poll) looks for a new visible one and lets the QML close
// then (SystemDialogBase.qml vlqtWaitingForWindow). Visible, because Qt's close() posts WM_CLOSE only to a visible window. A fix of hide()
// in Qt (stop the timer) makes the wait unnecessary.
// DESTROY and RESET cannot wait: the helper goes with the item. Before its timer ran, the timer goes with it and no window comes
// (vlqtOpenPending). After, the dialog's thread holds the native dialog and shows its window later with no one left to close it: the
// window of such an orphan is closed once it is visible (closeOrphanDialogs). An orphan takes the first new visible dialog window; a file
// dialog of another element that comes up in the same moment can be the one it closes.
//
// Qt private API (listed in elements/elements.h): QQuickPlatform{Color,Font,Message}Dialog::dialog(), the dialog Qt Quick draws (styleQuickDialog).

namespace {

constexpr const char* kFileDialogQml = "qrc:/vlqt/qml/elements/FileDialogElement.qml";
constexpr const char* kFolderDialogQml = "qrc:/vlqt/qml/elements/FolderDialogElement.qml";
constexpr const char* kColorDialogQml = "qrc:/vlqt/qml/elements/ColorDialogElement.qml";
constexpr const char* kFontDialogQml = "qrc:/vlqt/qml/elements/FontDialogElement.qml";
constexpr const char* kMessageDialogQml = "qrc:/vlqt/qml/elements/MessageDialogElement.qml";

// QPlatformDialogHelper::StandardButton values of the 13 buttons the public DialogButton enum has.
constexpr qint32 standardButtonBits = 0x400 | 0x800 | 0x4000 | 0x10000 | 0x40000 | 0x80000 | 0x100000 | 0x200000 | 0x400000 | 0x800000
    | 0x1000000 | 0x2000000 | 0x4000000;

#ifdef Q_OS_WIN
bool waitsForWindow(const ElementEntry& n)
{
    return n.type == VLQT_ELEMENT_TYPE_FILE_DIALOG || n.type == VLQT_ELEMENT_TYPE_FOLDER_DIALOG;
}

// The Win32 dialog class, the class of the window of a native file or folder dialog.
constexpr wchar_t dialogClass[] = L"#" L"32770";

// The windows of the Win32 dialog class in this process, shown or not.
QList<qulonglong> dialogWindows()
{
    QList<qulonglong> list;
    EnumWindows(
        [](HWND h, LPARAM p) -> BOOL {
            DWORD pid = 0;
            GetWindowThreadProcessId(h, &pid);
            wchar_t cls[8];
            if (pid == GetCurrentProcessId() && GetClassNameW(h, cls, 8) == 6 && wcscmp(cls, dialogClass) == 0)
                reinterpret_cast<QList<qulonglong>*>(p)->push_back(qulonglong(reinterpret_cast<quintptr>(h)));
            return TRUE;
        },
        reinterpret_cast<LPARAM>(&list));
    return list;
}

// A dialog window of the process that is visible and not in before.
HWND newVisibleDialogWindow(const QList<qulonglong>& before)
{
    for (const qulonglong h : dialogWindows()) {
        const auto w = reinterpret_cast<HWND>(quintptr(h));
        if (!before.contains(h) && IsWindowVisible(w))
            return w;
    }
    return nullptr;
}

bool dialogVisible(const ElementEntry& n)
{
    const QObject* d = n.item->property("vlqtDialogObject").value<QObject*>();
    return d && d->property("visible").toBool();
}

// The destroyed elements whose dialog's thread had started before their window was visible.
struct OrphanDialog {
    QList<qulonglong> before; // the dialog windows before its open and those closed for other orphans since
    QDeadlineTimer deadline;  // the thread failed to show it
};
std::vector<OrphanDialog> s_orphans;
QPointer<QTimer> s_orphanTimer; // a child of the application: goes with it

void closeOrphanDialogs()
{
    for (size_t i = 0; i < s_orphans.size();) {
        const HWND w = newVisibleDialogWindow(s_orphans[i].before);
        if (w) {
            // What Qt's close() does with a visible dialog window.
            PostMessageW(w, WM_CLOSE, 0, 0);
            for (OrphanDialog& o : s_orphans)
                o.before.push_back(qulonglong(reinterpret_cast<quintptr>(w)));
        }
        if (w || s_orphans[i].deadline.hasExpired())
            s_orphans.erase(s_orphans.begin() + std::ptrdiff_t(i));
        else
            ++i;
    }
    if (s_orphans.empty() && s_orphanTimer)
        s_orphanTimer->stop();
}

void adoptOrphanDialog(const QList<qulonglong>& before)
{
    s_orphans.push_back({before, QDeadlineTimer(10000)});
    if (!s_orphanTimer) {
        s_orphanTimer = new QTimer(QCoreApplication::instance());
        s_orphanTimer->setInterval(20);
        QObject::connect(s_orphanTimer, &QTimer::timeout, closeOrphanDialogs);
    }
    s_orphanTimer->start();
}
#endif

// A dialog that Qt Quick draws itself (QtQuick.Dialogs.quickimpl: ColorDialog, FontDialog and MessageDialog on Windows, every
// dialog where the platform has none) is a Dialog of Qt's own QML. Its controls come from the VLQt style, but no SET_STYLE reaches
// them: the items under the dialog follow the element's style (VlStyle::setScope), and SystemDialogBase.qml gives the dialog the look
// of that style (vlqtQuickDialog). Qt creates the dialog in the first open(); the QML dialog's helper (a child of it) holds it.
void styleQuickDialog(ElementEntry& n)
{
    const auto* d = n.item->property("vlqtDialogObject").value<QObject*>();
    if (!d)
        return;
    QObject* impl = nullptr;
    for (QObject* o : d->findChildren<QObject*>()) {
        if (auto* c = qobject_cast<QQuickPlatformColorDialog*>(o))
            impl = c->dialog();
        else if (auto* f = qobject_cast<QQuickPlatformFontDialog*>(o))
            impl = f->dialog();
        else if (auto* m = qobject_cast<QQuickPlatformMessageDialog*>(o))
            impl = m->dialog();
        if (impl)
            break;
    }
    if (!impl || n.item->property("vlqtQuickDialog").value<QObject*>() == impl)
        return;
    // The contentItem, header and footer of a Dialog are children of its popup item.
    const auto* content = impl->property("contentItem").value<QQuickItem*>();
    if (!content || !content->parentItem())
        return;
    VlStyle::setScope(content->parentItem(), qobject_cast<VlStyle*>(qmlAttachedPropertiesObject<VlStyle>(n.item, true)));
    n.item->setProperty("vlqtQuickDialog", QVariant::fromValue(impl));
}

bool setOpen(Elements&, ElementEntry& n, const ResolvedProp&, const Value& v, std::string&)
{
#ifdef Q_OS_WIN
    const bool opens = v.b && waitsForWindow(n) && !dialogVisible(n);
    if (opens) {
        n.item->setProperty("vlqtWaitForWindow", true);
        n.item->setProperty("vlqtWindowsBefore", QVariant::fromValue(dialogWindows()));
    }
#endif
    callQml(n.item, "vlqtSetOpen", v.b);
#ifdef Q_OS_WIN
    if (opens && dialogVisible(n)) {
        // Qt's helper starts the dialog's thread from a zero timer that open() posted; this one, posted after it, runs in the same pump.
        n.item->setProperty("vlqtOpenPending", true);
        QTimer::singleShot(0, n.item, [item = n.item] { item->setProperty("vlqtOpenPending", false); });
    }
#endif
    if (v.b)
        styleQuickDialog(n);
    return true;
}

// The dialog of an element that goes away or is reset closes without events.
void closeBeforeDestroy(QQuickItem* item)
{
#ifdef Q_OS_WIN
    // A dialog that opened when its element got a window (SystemDialogBase.qml, vlqtOpenPending never set) counts as started.
    if (item->property("vlqtWaitingForWindow").toBool() && !item->property("vlqtOpenPending").toBool())
        adoptOrphanDialog(item->property("vlqtWindowsBefore").value<QList<qulonglong>>());
#endif
    callQml(item, "vlqtForceClose");
}

QUrl folderUrl(const QString& path)
{
    return path.isEmpty() ? QUrl() : QUrl::fromLocalFile(path);
}

// FolderDialog: the start folder as a file URL.
bool setFolder(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    return writeQml(n.item, rp, folderUrl(toQString(v)), err);
}

// FileDialog: the folder and the file are kept as the text that was sent, and both URLs are made from the two texts, whichever came last: a
// file name without a folder part is a name in the folder (the suggested name of a save dialog).
void updateFileUrls(QQuickItem* item)
{
    const QString folder = item->property("vlqtFolderText").toString();
    const QString file = item->property("vlqtFileText").toString();
    QUrl selected;
    if (!file.isEmpty())
        selected = QUrl::fromLocalFile(QDir::isAbsolutePath(file) || folder.isEmpty() ? file : QDir(folder).filePath(file));
    item->setProperty("vlqtCurrentFolder", folderUrl(folder));
    item->setProperty("vlqtSelectedFile", selected);
}

bool setFileFolderText(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    if (!writeQml(n.item, rp, toQString(v), err))
        return false;
    updateFileUrls(n.item);
    return true;
}

bool setFileMode(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    return checkEnum<0, 1, 2>(v, err) && writeQml(n.item, rp, v.i, err);
}

bool setNameFilters(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    return writeQml(n.item, rp, v.strings, err);
}

bool setColor(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    return writeQml(n.item, rp, toColor(v.f), err);
}

// FontDialog: the start font, one QML font property that each of the four pins changes a field of.
bool writeFont(ElementEntry& n, const ResolvedProp& rp, const QFont& font, std::string& err)
{
    return writeQml(n.item, rp, font, err);
}

QFont startFont(const ElementEntry& n, const ResolvedProp& rp)
{
    return rp.prop.read(n.item).value<QFont>();
}

bool setFontFamily(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    QFont font = startFont(n, rp);
    font.setFamily(resolveFontFamily(toQString(v)));
    return writeFont(n, rp, font, err);
}

bool setFontSize(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    int px = 0;
    if (!pixelSizeFromWire(v.f[0], px, err))
        return false;
    QFont font = startFont(n, rp);
    font.setPixelSize(px);
    return writeFont(n, rp, font, err);
}

bool setFontWeight(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    if (v.i < 1 || v.i > 1000) {
        err = "font weight must be 1..1000";
        return false;
    }
    QFont font = startFont(n, rp);
    font.setWeight(QFont::Weight(v.i));
    return writeFont(n, rp, font, err);
}

bool setFontItalic(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    QFont font = startFont(n, rp);
    font.setItalic(v.b);
    return writeFont(n, rp, font, err);
}

// MessageDialog: Qt's buttons; 0 (no button, nothing to close it with) and bits that are no standard button are rejected.
bool setButtons(Elements&, ElementEntry& n, const ResolvedProp& rp, const Value& v, std::string& err)
{
    if (v.i == 0 || (v.i & ~standardButtonBits) != 0) {
        err = "invalid standard button bits " + std::to_string(v.i);
        return false;
    }
    return writeQml(n.item, rp, v.i, err);
}

TypeDef systemDialog(quint16 id, const char* name, const char* qml, std::vector<PropDef> props)
{
    props.insert(props.begin(), {
        {VLQT_PROPERTY_VALUE, VLQT_VALUE_TYPE_BOOL, setOpen, nullptr},
        {VLQT_PROPERTY_TITLE, VLQT_VALUE_TYPE_STRING, setQmlString, "vlqtTitle"},
    });
    TypeDef t{id, name, qml, std::move(props)};
    t.beforeDestroy = closeBeforeDestroy;
    // The base style (C# StylableElements.TakesBaseStyle) for the dialog Qt Quick draws (styleQuickDialog).
    t.styled = true;
    return t;
}

} // namespace

void pollSystemDialog(const ElementEntry& n)
{
#ifdef Q_OS_WIN
    if (!waitsForWindow(n) || !n.item->property("vlqtWaitingForWindow").toBool())
        return;
    if (newVisibleDialogWindow(n.item->property("vlqtWindowsBefore").value<QList<qulonglong>>()))
        callQml(n.item, "vlqtDialogStarted");
#else
    Q_UNUSED(n);
#endif
}

TypeDef fileDialogType()
{
    return systemDialog(VLQT_ELEMENT_TYPE_FILE_DIALOG, "FILE_DIALOG", kFileDialogQml,
        {
            {VLQT_PROPERTY_FILE_MODE, VLQT_VALUE_TYPE_I32, setFileMode, "vlqtFileMode"},
            {VLQT_PROPERTY_NAME_FILTERS, VLQT_VALUE_TYPE_LIST, setNameFilters, "vlqtNameFilters"},
            {VLQT_PROPERTY_CURRENT_FOLDER, VLQT_VALUE_TYPE_STRING, setFileFolderText, "vlqtFolderText"},
            {VLQT_PROPERTY_SELECTED_FILE, VLQT_VALUE_TYPE_STRING, setFileFolderText, "vlqtFileText"},
        });
}

TypeDef folderDialogType()
{
    return systemDialog(VLQT_ELEMENT_TYPE_FOLDER_DIALOG, "FOLDER_DIALOG", kFolderDialogQml,
        {
            {VLQT_PROPERTY_CURRENT_FOLDER, VLQT_VALUE_TYPE_STRING, setFolder, "vlqtCurrentFolder"},
        });
}

TypeDef colorDialogType()
{
    return systemDialog(VLQT_ELEMENT_TYPE_COLOR_DIALOG, "COLOR_DIALOG", kColorDialogQml,
        {
            {VLQT_PROPERTY_COLOR, VLQT_VALUE_TYPE_COLOR, setColor, "vlqtColor"},
            {VLQT_PROPERTY_SHOW_ALPHA, VLQT_VALUE_TYPE_BOOL, setQmlBool, "vlqtShowAlpha"},
        });
}

TypeDef fontDialogType()
{
    return systemDialog(VLQT_ELEMENT_TYPE_FONT_DIALOG, "FONT_DIALOG", kFontDialogQml,
        {
            {VLQT_PROPERTY_FONT_FAMILY, VLQT_VALUE_TYPE_STRING, setFontFamily, "vlqtFont"},
            {VLQT_PROPERTY_FONT_SIZE, VLQT_VALUE_TYPE_F32, setFontSize, "vlqtFont"},
            {VLQT_PROPERTY_FONT_WEIGHT, VLQT_VALUE_TYPE_I32, setFontWeight, "vlqtFont"},
            {VLQT_PROPERTY_FONT_ITALIC, VLQT_VALUE_TYPE_BOOL, setFontItalic, "vlqtFont"},
        });
}

TypeDef messageDialogType()
{
    return systemDialog(VLQT_ELEMENT_TYPE_MESSAGE_DIALOG, "MESSAGE_DIALOG", kMessageDialogQml,
        {
            {VLQT_PROPERTY_TEXT, VLQT_VALUE_TYPE_STRING, setQmlString, "vlqtText"},
            {VLQT_PROPERTY_INFORMATIVE_TEXT, VLQT_VALUE_TYPE_STRING, setQmlString, "vlqtInformativeText"},
            {VLQT_PROPERTY_DETAILED_TEXT, VLQT_VALUE_TYPE_STRING, setQmlString, "vlqtDetailedText"},
            {VLQT_PROPERTY_STANDARD_BUTTONS, VLQT_VALUE_TYPE_I32, setButtons, "vlqtButtons"},
        });
}

} // namespace vlqt