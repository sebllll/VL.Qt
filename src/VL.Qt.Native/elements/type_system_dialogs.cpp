#include "elements/type_system_dialogs.h"
#include "elements/text_style.h"
#include "style/vl_style.h"

#include <QtQuickDialogs2/private/qquickabstractdialog_p.h>
#include <QtQuickDialogs2QuickImpl/private/qquickcolordialogimpl_p.h>
#include <QtQuickDialogs2QuickImpl/private/qquickfontdialogimpl_p.h>
#include <QtQuickDialogs2QuickImpl/private/qquickmessagedialogimpl_p.h>
#include <QtQuickDialogs2QuickImpl/private/qquickplatformcolordialog_p.h>
#include <QtQuickDialogs2QuickImpl/private/qquickplatformfontdialog_p.h>
#include <QtQuickDialogs2QuickImpl/private/qquickplatformmessagedialog_p.h>

#include <QtCore/QCoreApplication>
#include <QtCore/QDir>
#include <QtCore/QPointer>
#include <QtCore/QTimer>
#include <QtCore/QUrl>
#include <QtGui/QFont>
#include <QtQuick/QQuickItem>

#include <algorithm>
#include <memory>
#include <string>
#include <utility>
#include <vector>

#ifdef Q_OS_WIN
#include <windows.h>
#include <processsnapshot.h>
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
// thread start on a null dialog and killed the process. So a close waits until the dialog window (the Win32 dialog class) is visible:
// pollSystemDialog (each poll) looks for it and lets the QML close then (SystemDialogBase.qml vlqtWaitingForWindow). Visible, because Qt's
// close() posts WM_CLOSE only to a visible window. A fix of hide() in Qt (stop the timer) makes the wait unnecessary.
// The element's own window is the one on the thread Qt started for it: the process has other windows of that class (dialogs of other elements,
// of vvvv, of other libraries), and dialogs of one window have the same owner. DialogThreadWatch sees the thread start.
// DESTROY and RESET cannot wait: the helper goes with the item. Before its timer ran, the timer goes with it and no window comes. After, the
// dialog's thread holds the native dialog and shows its window later with no one left to close it: the window of such an orphan is closed
// once it is visible (closeOrphanDialogs).
//
// Qt private API (listed in elements/elements.h): QQuickPlatform{Color,Font,Message}Dialog::dialog(), the dialog Qt Quick draws (styleQuickDialog);
// QQuickAbstractDialog::handle(), the platform's helper of a dialog (DialogThreadWatch).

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

// A thread of this process. The open handle keeps its id from being given to another thread.
struct DialogThread {
    DWORD id = 0;
    std::shared_ptr<void> handle;

    bool ended() const { return !handle || WaitForSingleObject(handle.get(), 0) == WAIT_OBJECT_0; }
};

quint64 ticks(const FILETIME& t)
{
    return quint64(t.dwHighDateTime) << 32 | t.dwLowDateTime;
}

quint64 now()
{
    FILETIME t;
    GetSystemTimePreciseAsFileTime(&t);
    return ticks(t);
}

// The thread of this process that was created in the span; none if there is none. A snapshot of this process only: one of all threads of
// the system (Toolhelp) took up to 40 ms on the Qt thread, this one 2 ms with 800 threads in the process.
DialogThread threadCreatedIn(quint64 from, quint64 to)
{
    DialogThread found;
    HPSS snapshot = nullptr;
    if (PssCaptureSnapshot(GetCurrentProcess(), PSS_CAPTURE_THREADS, 0, &snapshot) != ERROR_SUCCESS)
        return found;
    HPSSWALK walk = nullptr;
    if (PssWalkMarkerCreate(nullptr, &walk) == ERROR_SUCCESS) {
        PSS_THREAD_ENTRY t;
        while (!found.handle && PssWalkSnapshot(snapshot, PSS_WALK_THREADS, walk, &t, sizeof(t)) == ERROR_SUCCESS) {
            if (ticks(t.CreateTime) < from || ticks(t.CreateTime) > to)
                continue;
            if (const HANDLE h = OpenThread(SYNCHRONIZE, FALSE, t.ThreadId))
                found = {t.ThreadId, std::shared_ptr<void>(h, CloseHandle)};
        }
        PssWalkMarkerFree(walk);
    }
    PssFreeSnapshot(GetCurrentProcess(), snapshot);
    return found;
}

// The visible window of the Win32 dialog class on the thread.
HWND visibleDialogWindow(const DialogThread& thread)
{
    HWND found = nullptr;
    // Thread id 0 has no windows.
    EnumThreadWindows(
        thread.id,
        [](HWND h, LPARAM p) -> BOOL {
            wchar_t cls[8];
            if (!IsWindowVisible(h) || GetClassNameW(h, cls, 8) != 6 || wcscmp(cls, dialogClass) != 0)
                return TRUE;
            *reinterpret_cast<HWND*>(p) = h;
            return FALSE;
        },
        reinterpret_cast<LPARAM>(&found));
    return found;
}

// Finds the thread Qt runs a native dialog in, at every open (also one that comes when the element gets a window). Qt gives no access to it,
// but its helper starts it in its timer event: it is the thread created during that event (about 50 us, one thread at every open measured).
// A child of the element's item.
class DialogThreadWatch final : public QObject {
public:
    DialogThreadWatch(QQuickAbstractDialog* dialog, QObject* parent) : QObject(parent)
    {
        // Emitted by open(), before the helper's timer runs.
        connect(dialog, &QQuickAbstractDialog::visibleChanged, this, [this, dialog] {
            if (!dialog->isVisible())
                return;
            m_started = false;
            m_thread = {};
            dialog->handle()->installEventFilter(this);
        });
    }

    static DialogThreadWatch* of(const QQuickItem* item)
    {
        return static_cast<DialogThreadWatch*>(item->property("vlqtThreadWatch").value<QObject*>());
    }

    // Qt has started the thread of the last open.
    bool started() const { return m_started; }
    const DialogThread& thread() const { return m_thread; }

    bool eventFilter(QObject* helper, QEvent* e) override
    {
        if (e->type() != QEvent::Timer)
            return false;
        helper->removeEventFilter(this);
        const quint64 from = now();
        helper->event(e);
        m_thread = threadCreatedIn(from, now());
        m_started = true;
        return true;
    }

private:
    bool m_started = false;
    DialogThread m_thread;
};

// The threads of the dialogs whose element was destroyed after their start and before their window was visible.
std::vector<DialogThread> s_orphans;
QPointer<QTimer> s_orphanTimer; // a child of the application: goes with it

void closeOrphanDialogs()
{
    s_orphans.erase(std::remove_if(s_orphans.begin(), s_orphans.end(),
                        [](const DialogThread& thread) {
                            const HWND w = visibleDialogWindow(thread);
                            // What Qt's close() does with a visible dialog window.
                            if (w)
                                PostMessageW(w, WM_CLOSE, 0, 0);
                            return w || thread.ended();
                        }),
        s_orphans.end());
    if (s_orphans.empty() && s_orphanTimer)
        s_orphanTimer->stop();
}

void adoptOrphanDialog(const DialogThread& thread)
{
    s_orphans.push_back(thread);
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
    if (v.b && waitsForWindow(n) && !DialogThreadWatch::of(n.item)) {
        if (auto* dialog = qobject_cast<QQuickAbstractDialog*>(n.item->property("vlqtDialogObject").value<QObject*>())) {
            n.item->setProperty("vlqtThreadWatch", QVariant::fromValue<QObject*>(new DialogThreadWatch(dialog, n.item)));
            n.item->setProperty("vlqtWaitForWindow", true);
        }
    }
#endif
    callQml(n.item, "vlqtSetOpen", v.b);
    if (v.b)
        styleQuickDialog(n);
    return true;
}

// The dialog of an element that goes away or is reset closes without events.
void closeBeforeDestroy(QQuickItem* item)
{
#ifdef Q_OS_WIN
    const DialogThreadWatch* watch = DialogThreadWatch::of(item);
    if (watch && watch->started() && item->property("vlqtWaitingForWindow").toBool())
        adoptOrphanDialog(watch->thread());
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
    const DialogThreadWatch* watch = DialogThreadWatch::of(n.item);
    // A thread that ended without showing its dialog leaves nothing to wait for.
    if (watch && watch->started() && (visibleDialogWindow(watch->thread()) || watch->thread().ended()))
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