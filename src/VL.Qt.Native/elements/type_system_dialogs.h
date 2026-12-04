/* elements/type_system_dialogs.h - entries of the type table for the system dialogs (type_system_dialogs.cpp). */
#pragma once

#include "elements/element_types.h"

namespace vlqt {

TypeDef fileDialogType();    // FILE_DIALOG 63
TypeDef folderDialogType();  // FOLDER_DIALOG 64
TypeDef colorDialogType();   // COLOR_DIALOG 65
TypeDef fontDialogType();    // FONT_DIALOG 66
TypeDef messageDialogType(); // MESSAGE_DIALOG 67

/* Every poll, for a system dialog: on Windows lets a FileDialog or FolderDialog close that waited for its dialog window once the window is
 * there (type_system_dialogs.cpp); nothing otherwise. */
void pollSystemDialog(const ElementEntry& n);

} // namespace vlqt
