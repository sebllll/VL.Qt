// Size/move trace: while the user drags a window border or title bar (Windows' modal size/move loop), records how
// long the thread needed between two mouse steps and how much of it went into Qt renders outside the pump, into pumps
// and into the rest (the host: patch, editor, GC). One Info line per drag in the category vlqt.sizemove, off by default
// (QT_LOGGING_RULES=vlqt.sizemove.info=true). Qt GUI thread. Windows only; elsewhere the pump hooks never see a drag.
#pragma once

class QGuiApplication;

namespace vlqt::sizemove {

// Installs the native event filter (Windows: platform/platform_win.cpp, initAfterApp).
void install(QGuiApplication& app);
// Around vlqt_app_process_events_for; cheap when no drag is traced.
void pumpBegin();
void pumpEnd();

} // namespace vlqt::sizemove
