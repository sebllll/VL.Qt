// The animation clock: QML animations run on the time of the host (vvvv's IFrameClock), advanced by
// vlqt_app_advance_animations. Qt times the animations of a thread with that thread's animation driver, so every thread
// that runs animations has one: the GUI thread, and each render thread, where the Animator types of an offscreen scene
// run (they follow the GUI thread's driver). Private Qt API in animation_clock.cpp: QAbstractAnimationTimer and
// QUnifiedTimer (the keep-alive timer), check on Qt updates (the list of the private classes is the head comment of
// elements/elements.h).
//
// The clock moves forward and holds. The driver ignores a time below the current one (several apps and offscreen renders
// share it), and Qt never rewinds an animation: after the clock has jumped back, a running QML animation holds its value
// until the clock passes the old time again (checked by the SmokeTest AnimationScrub). Only values that vvvv computes
// from the time are scrubbable.
#pragma once

#include <QtCore/QtTypes>

namespace vlqt::clock {

// Installs on the calling thread the animation driver bound to vvvv time and the keep-alive timer that keeps it running
// (vlqt_app_init; the start of a render thread).
void install();

// Advances the animations of the GUI thread to the host time (vlqt_app_advance_animations). GUI thread. VLQT_OK;
// VLQT_ERR_NOT_INITIALIZED before install(); VLQT_ERR_BAD_ARGUMENT for a time that is NaN, infinite or does not fit the
// millisecond counter of Qt.
int advance(double seconds);

// The time of the calling thread's driver in milliseconds. After install().
qint64 time();

// Advances the animations of a render thread to ms, the time() of the GUI thread. That render thread, after install().
void advanceRenderThread(qint64 ms);
} // namespace vlqt::clock
