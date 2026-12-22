cmake_minimum_required(VERSION 3.21)
project(vlqt LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

# Default RID from the architecture of the compiler (the build scripts and presets pass -DVLQT_RID anyway).
if(WIN32)
    if(CMAKE_CXX_COMPILER_ARCHITECTURE_ID STREQUAL "ARM64")
        set(_vlqt_default_rid "win-arm64")
    else()
        set(_vlqt_default_rid "win-x64")
    endif()
elseif(CMAKE_SYSTEM_PROCESSOR MATCHES "^(aarch64|arm64)$")
    set(_vlqt_default_rid "linux-arm64")
else()
    set(_vlqt_default_rid "linux-x64")
endif()
set(VLQT_RID "${_vlqt_default_rid}" CACHE STRING "Target runtime identifier")
set(VLQT_OUT_DIR "${CMAKE_CURRENT_SOURCE_DIR}/../../runtimes/${VLQT_RID}/native" CACHE PATH "Deployment folder")
cmake_path(NORMAL_PATH VLQT_OUT_DIR)

find_package(Qt6 6.12 REQUIRED COMPONENTS Gui GuiPrivate Qml Quick QuickPrivate QuickControls2 QuickDialogs2 QuickDialogs2Private QuickDialogs2UtilsPrivate QuickDialogs2QuickImplPrivate QuickTemplates2Private Multimedia ShaderTools ShaderToolsPrivate QuickShapes QuickShapesPrivate)
qt_standard_project_setup()

add_library(vlqt SHARED)
target_include_directories(vlqt PRIVATE ${CMAKE_CURRENT_SOURCE_DIR})
# One file per line, grouped by the folders of the target layout. Files that still lie at the top level move into
# their group folder as the cuts of the native layer land.
target_sources(vlqt PRIVATE
    # Contract headers
    vlqt.h
    vlqt_test.h
    protocol.h
    wire.h

    # app/: start and pump, exports and last error, log, animation clock, render gate, scene change count, input delivery,
    # app fonts
    app/animation_clock.cpp
    app/animation_clock.h
    app/app.cpp
    app/app.h
    app/exports.h
    app/fonts.cpp
    app/fonts.h
    app/input_delivery.cpp
    app/last_error.cpp
    app/last_error.h
    app/log.cpp
    app/log.h
    app/render_gate.cpp
    app/render_gate.h
    app/scene_change.cpp
    app/scene_change.h
    app/thread_name.h

    # platform/: platform.h here, the sources of one platform in the if(WIN32) block below
    platform/platform.h

    # window/: the scene handle, windows and their filters, focus release, injected touch
    window/focus_release.cpp
    window/focus_release.h
    window/scene_handle.h
    window/touch_input.cpp
    window/window.cpp
    window/window.h
    window/window_exports.cpp
    window/window_filters.cpp
    window/window_filters.h

    # scene/: object table, command decoder, event queue, measurement, input handlers, previous-frame layer
    scene/clear_state.cpp
    scene/clear_state.h
    scene/commands.cpp
    scene/commands.h
    scene/event_queue.cpp
    scene/event_queue.h
    scene/handlers.cpp
    scene/handlers.h
    scene/key_handler.cpp
    scene/key_handler.h
    scene/measure.cpp
    scene/measure.h
    scene/previous_frame_layer.cpp
    scene/previous_frame_layer.h
    scene/scene.cpp
    scene/scene.h
    scene/touch_handler.cpp
    scene/touch_handler.h

    # elements/: element types and their properties, geometry, Group frame, effect sources
    elements/effect_sources.cpp
    elements/element_entry.h
    elements/element_types.cpp
    elements/element_types.h
    elements/elements.cpp
    elements/elements.h
    elements/geometry.cpp
    elements/geometry.h
    elements/group_item.cpp
    elements/group_item.h
    elements/positioner_align.cpp
    elements/positioner_align.h
    elements/rich_text_item.cpp
    elements/rich_text_item.h
    elements/shape_item.h
    elements/shape_path_element.cpp
    elements/shape_path_element.h
    elements/text_style.cpp
    elements/text_style.h
    elements/type_controls.cpp
    elements/type_image.cpp
    elements/type_layout.cpp
    elements/type_layout_containers.cpp
    elements/type_menu.cpp
    elements/type_navigation.cpp
    elements/type_popup.cpp
    elements/type_qml.cpp
    elements/type_rich_text.cpp
    elements/type_rectangle.cpp
    elements/type_shader.cpp
    elements/type_shape.cpp
    elements/type_system_dialogs.cpp
    elements/type_system_dialogs.h
    elements/type_text.cpp
    elements/type_video.cpp
    elements/type_views.cpp
    elements/type_views.h
    elements/type_tree_view.cpp
    elements/type_tree_view.h
    elements/type_table_view.cpp
    elements/type_table_view.h

    # effects/ and user_qml/
    effects/effect_chain.cpp
    effects/effect_chain.h
    effects/effect_chain_desc.h
    effects/effect_chain_item.cpp
    effects/effect_chain_item.h
    effects/layer_requests.cpp
    effects/layer_requests.h
    effects/shader_item.cpp
    effects/shader_item.h
    effects/shader_material.cpp
    effects/shader_material.h
    user_qml/qml_item.cpp
    user_qml/qml_item.h
    user_qml/qml_watcher.cpp
    user_qml/qml_watcher.h
    user_qml/qml_wire.cpp
    user_qml/qml_wire.h

    # style/
    style/vl_style.cpp
    style/vl_style.h

    # resources/
    resources/pixel_format.cpp
    resources/change_watch.h
    resources/pixel_format.h
    resources/resource_events.cpp
    resources/resource_events.h
    resources/resource_exports.cpp
    resources/resource_kind.h
    resources/resource_manager.cpp
    resources/resource_manager.h
    resources/resource_registry.cpp
    resources/resource_workers.cpp
    resources/resource_workers.h
    resources/resources.cpp
    resources/resources.h
    resources/image_texture_cache.cpp
    resources/image_texture_cache.h
    resources/qt_image_item.cpp
    resources/qt_image_item.h
    resources/audio_tap.cpp
    resources/audio_tap.h
    resources/gpu_texture.cpp
    resources/gpu_texture.h
    resources/image_kind.cpp
    resources/image_kind.h
    resources/image_resource.h
    resources/image_upload_rhi.cpp
    snapshot_resource.cpp
    snapshot_resource.h
    image_writer.cpp
    image_writer.h
    shader_resource.cpp
    shader_resource.h

    # device/
    device/context_lock.cpp
    device/context_lock.h
    device/device.cpp
    device/device.h
    device/render_thread.cpp
    device/render_thread.h
    device/renderer_info.cpp
    device/renderer_info.h

    # offscreen/
    offscreen/offscreen.h
    offscreen/offscreen_scene.cpp
    offscreen/offscreen_scene.h
    offscreen/offscreen_input.cpp
    offscreen/offscreen_exports.cpp

    # diagnostics/: perf monitor (statistics, hooks, pages, graph and timeline items), debug overlay, size/move trace
    diagnostics/debug_overlay.cpp
    diagnostics/debug_overlay.h
    diagnostics/overlay_geometry.h
    diagnostics/overlay_software.h
    diagnostics/perf.h
    diagnostics/perf_exports.cpp
    diagnostics/perf_items.cpp
    diagnostics/perf_items.h
    diagnostics/perf_monitor.cpp
    diagnostics/perf_monitor.h
    diagnostics/perf_pages.cpp
    diagnostics/perf_pages.h
    diagnostics/perf_stats.cpp
    diagnostics/perf_stats.h
    diagnostics/sizemove_trace.cpp
    diagnostics/sizemove_trace.h

    # test/: the test exports of vlqt_test.h are in every build; only the SmokeTest and the unit tests call them
    test/test_dialogs.cpp
    test/test_hooks.h
    test/test_input.cpp
    test/test_probes.cpp
    test/test_resource_kind.cpp)
target_compile_definitions(vlqt PRIVATE VLQT_BUILD
    # windows.h without the min/max macros (std::min/std::max) and without the rarely used APIs
    $<$<PLATFORM_ID:Windows>:NOMINMAX;WIN32_LEAN_AND_MEAN>)
# Base style "VLQt": Qt Quick Controls style module embedded in QtNative (qrc:/qt/qml/VLQt, on the engine's
# default import path), nothing to deploy. Plain resources + hand-written qmldir: no qmlcachegen/plugin target; the
# C++ part (attached VlStyle) is registered at app start as module VLQt.Style (style/vl_style.cpp). Controls without a file
# here fall back to Basic (qmldir "import QtQuick.Controls.Basic auto"). A new control = <Control>.qml in style/VLQt,
# a line "<Control> 1.0 <Control>.qml" in its qmldir and the file in FILES below.
qt_add_resources(vlqt "vlqt_style"
    PREFIX "/qt/qml/VLQt"
    BASE "${CMAKE_CURRENT_SOURCE_DIR}/style/VLQt"
    FILES
        style/VLQt/qmldir
        style/VLQt/Button.qml
        style/VLQt/Slider.qml
        style/VLQt/CheckBox.qml
        style/VLQt/Switch.qml
        style/VLQt/SpinBox.qml
        style/VLQt/TextField.qml
        style/VLQt/RoundButton.qml
        style/VLQt/ToolButton.qml
        style/VLQt/RadioButton.qml
        style/VLQt/DelegateContent.qml
        style/VLQt/DelegateBackground.qml
        style/VLQt/ItemDelegate.qml
        style/VLQt/CheckDelegate.qml
        style/VLQt/RadioDelegate.qml
        style/VLQt/SwitchDelegate.qml
        style/VLQt/SwipeDelegate.qml
        style/VLQt/TreeViewDelegate.qml
        style/VLQt/DelegateAction.qml
        style/VLQt/DelayButton.qml
        style/VLQt/ComboBox.qml
        style/VLQt/Dial.qml
        style/VLQt/RangeSlider.qml
        style/VLQt/Tumbler.qml
        style/VLQt/ProgressBar.qml
        style/VLQt/BusyIndicator.qml
        style/VLQt/PageIndicator.qml
        style/VLQt/TabBar.qml
        style/VLQt/TabButton.qml
        style/VLQt/SwipeView.qml
        style/VLQt/StackView.qml
        style/VLQt/Drawer.qml
        style/VLQt/Popup.qml
        style/VLQt/Dialog.qml
        style/VLQt/DialogButtonBox.qml
        style/VLQt/Frame.qml
        style/VLQt/Pane.qml
        style/VLQt/GroupBox.qml
        style/VLQt/Page.qml
        style/VLQt/SplitView.qml
        style/VLQt/Menu.qml
        style/VLQt/MenuItem.qml
        style/VLQt/MenuBar.qml
        style/VLQt/MenuBarItem.qml
        style/VLQt/MenuSeparator.qml
        style/VLQt/ToolSeparator.qml)
# Built-in QML: the QML of the element types (qml/elements), the effect chain stages (qml/effects), the input handlers
# (qml/handlers) and the perf overlay (qml/perf), loaded as qrc:/vlqt/qml/<folder>/<File>.qml (TypeDef::qmlUrl, effects/effect_chain.cpp,
# scene/handlers.cpp, diagnostics/perf_monitor.cpp). Files of elements and handlers end in "Element": a file Button.qml with
# Button {} would instantiate itself (QML resolves a type from the file's own folder first). windeployqt and
# tools/deploy-linux.sh scan qml/ for the Qt modules these files import. A new file = a line below.
qt_add_resources(vlqt "vlqt_qml"
    PREFIX "/vlqt"
    FILES
        qml/elements/ButtonElement.qml
        qml/elements/ComboBoxElement.qml
        qml/elements/DialElement.qml
        qml/elements/RangeSliderElement.qml
        qml/elements/TextAreaElement.qml
        qml/elements/TumblerElement.qml
        qml/elements/ProgressBarElement.qml
        qml/elements/BusyIndicatorElement.qml
        qml/elements/PageIndicatorElement.qml
        qml/elements/TabBarElement.qml
        qml/elements/TabButtonElement.qml
        qml/elements/SwipeViewElement.qml
        qml/elements/StackViewElement.qml
        qml/elements/DrawerElement.qml
        qml/elements/PopupElement.qml
        qml/elements/MenuElement.qml
        qml/elements/MenuItemElement.qml
        qml/elements/MenuBarElement.qml
        qml/elements/MenuSeparatorElement.qml
        qml/elements/ToolSeparatorElement.qml
        qml/elements/DialogElement.qml
        qml/elements/FrameElement.qml
        qml/elements/PaneElement.qml
        qml/elements/GroupBoxElement.qml
        qml/elements/PageElement.qml
        qml/elements/ScrollViewElement.qml
        qml/elements/SplitViewElement.qml
        qml/elements/DelayButtonElement.qml
        qml/elements/RadioButtonElement.qml
        qml/elements/RoundButtonElement.qml
        qml/elements/ToolButtonElement.qml
        qml/elements/CheckBoxElement.qml
        qml/elements/SliderElement.qml
        qml/elements/SpinBoxElement.qml
        qml/elements/SwitchElement.qml
        qml/elements/TextFieldElement.qml
        qml/elements/VideoElement.qml
        qml/elements/SystemDialogBase.qml
        qml/elements/FileDialogElement.qml
        qml/elements/FolderDialogElement.qml
        qml/elements/ColorDialogElement.qml
        qml/elements/FontDialogElement.qml
        qml/elements/MessageDialogElement.qml
        qml/elements/ItemViewSlot.qml
        qml/elements/ListViewElement.qml
        qml/elements/GridViewElement.qml
        qml/elements/TreeViewElement.qml
        qml/elements/TableViewElement.qml
        qml/elements/HorizontalHeaderViewElement.qml
        qml/elements/VerticalHeaderViewElement.qml
        qml/elements/ItemDelegateElement.qml
        qml/elements/CheckDelegateElement.qml
        qml/elements/RadioDelegateElement.qml
        qml/elements/SwitchDelegateElement.qml
        qml/elements/SwipeDelegateElement.qml
        qml/effects/ChainRoot.qml
        qml/effects/MultiStage.qml
        qml/effects/PassStage.qml
        qml/handlers/DragHandlerElement.qml
        qml/handlers/HoverHandlerElement.qml
        qml/handlers/LinkHandlerElement.qml
        qml/handlers/PinchHandlerElement.qml
        qml/handlers/PointHandlerElement.qml
        qml/handlers/TapHandlerElement.qml
        qml/handlers/ToolTipHandlerElement.qml
        qml/handlers/WheelHandlerElement.qml
        qml/perf/perf_overlay.qml)
# Default window icon: PNGs in several sizes (scaled from docs/icon/icon.png) embedded as
# :/vlqt/icon/default-<size>.png, so it also shows in an export without a file next to it. Artwork replaceable: same
# file names; a new size = file in icon/ plus a line below and in window/window.cpp (defaultIcon).
qt_add_resources(vlqt "vlqt_icon"
    PREFIX "/vlqt/icon"
    BASE "${CMAKE_CURRENT_SOURCE_DIR}/icon"
    FILES
        icon/default-16.png
        icon/default-24.png
        icon/default-32.png
        icon/default-48.png
        icon/default-64.png
        icon/default-128.png
        icon/default-256.png)
# Sanitizer builds (Linux, gcc/clang): only QtNative is instrumented, the host (dotnet) gets the runtime per
# LD_PRELOAD (tools/test-linux.sh --sanitize). Own build/out dir (presets linux-*-asan/-tsan, build-native.sh --sanitize).
set(VLQT_SANITIZE "" CACHE STRING "Sanitizer for QtNative: empty, address or thread")
set_property(CACHE VLQT_SANITIZE PROPERTY STRINGS "" address thread)
if(VLQT_SANITIZE)
    if(WIN32 OR NOT VLQT_SANITIZE MATCHES "^(address|thread)$")
        message(FATAL_ERROR "VLQT_SANITIZE='${VLQT_SANITIZE}' not supported (Linux only: address or thread)")
    endif()
    target_compile_options(vlqt PRIVATE -fsanitize=${VLQT_SANITIZE} -fno-omit-frame-pointer -g)
    target_link_options(vlqt PRIVATE -fsanitize=${VLQT_SANITIZE})
endif()
# GuiPrivate: QRhi (GPU timestamps). QuickPrivate: QQuickRectangle, QQuickText (elements/type_*.cpp), QQuickPointerDeviceHandler (scene/touch_handler.h); the list of private classes is the head comment of elements/elements.h, check on Qt updates.
# QuickControls2: QQuickStyle. QuickDialogs2: the QML module QtQuick.Dialogs of the system dialogs (elements/type_system_dialogs.cpp); the QML
# files import it and windeployqt deploys it with its plugins. QuickDialogs2Private (and QuickDialogs2UtilsPrivate, which its headers
# include): the platform's helper of a file or folder dialog (DialogThreadWatch, there). QuickDialogs2QuickImplPrivate (and QuickTemplates2Private, which its
# headers include): the dialog Qt Quick draws for a system dialog (elements/type_system_dialogs.cpp styleQuickDialog, listed in elements/elements.h). Multimedia: QAudioBufferOutput of the audio tap (deployed for the Video element anyway).
target_link_libraries(vlqt PRIVATE Qt6::Gui Qt6::GuiPrivate Qt6::Qml Qt6::Quick Qt6::QuickPrivate Qt6::QuickControls2 Qt6::QuickDialogs2 Qt6::QuickDialogs2Private Qt6::QuickDialogs2UtilsPrivate Qt6::QuickDialogs2QuickImplPrivate Qt6::QuickTemplates2Private Qt6::Multimedia)
# ShaderToolsPrivate: QShaderBaker (runtime bake of ShaderEffect sources). rhi/qshaderbaker.h lies only in the
# versioned include dir (include/QtShaderTools/<ver>/QtShaderTools), which just the Private target adds (RHI API,
# limited compatibility guarantees: check on Qt updates). Qt6ShaderTools is deployed next to QtNative.
target_link_libraries(vlqt PRIVATE Qt6::ShaderTools Qt6::ShaderToolsPrivate)
# QuickShapes: Shape/ShapePath for Line, Polyline, Polygon, Path. QuickShapesPrivate: QQuickShape/QQuickShapePath
# (qquickshape_p.h, qquickshape_p_p.h) built from C++ with typed setters (makeShape in elements/type_shape.cpp); ShapePathElement (elements/shape_path_element.h)
# subclasses the private QQuickCurve of QuickPrivate (qquickpath_p.h). Private API, limited compatibility guarantees:
# check on Qt updates. Qt6QuickShapes and qml/QtQuick/Shapes are deployed next to QtNative (imported by qml/deploy.qml).
target_link_libraries(vlqt PRIVATE Qt6::QuickShapes Qt6::QuickShapesPrivate)
if(WIN32)
    target_sources(vlqt PRIVATE
        # platform/: D3D11, dialog keys for vvvv's message loop, borderless, DllMain
        platform/platform_win.cpp
        # offscreen/: the D3D11 binding and the frames of a scene; linear_pass converts QtTexture into SRGB and float textures;
        # d3dcompiler_47.dll ships with Windows 10 and up
        offscreen/offscreen_binding.cpp
        offscreen/offscreen_render.cpp
        offscreen/linear_pass.cpp
        offscreen/linear_pass.h
        # resources/: the worker upload path of images (D3D11)
        resources/image_upload_d3d11.cpp
        resources/image_upload_d3d11.h
        # test/: D3D11On12 test device of vlqt_test_device_lost; d3d12.dll is loaded at run time, not linked
        test/test_device.cpp
        test/test_device.h)
    # device.cpp: one D3D11 device per process
    target_link_libraries(vlqt PRIVATE d3d11 dxgi d3dcompiler)
else()
    target_sources(vlqt PRIVATE
        # platform/: WSLg GPU default and its OpenGL check (runs vlqt-glprobe, below), display check, fallback font,
        # borderless, one VSync window per pump on X11, unload hook
        platform/platform_linux.cpp
        # GLX calls on the current drawable: X geometry for the offscreen platform's window grabs, swap interval of xcb
        # windows. Uses the X11 headers that Qt's OpenGL dependency brings (libgl-dev); libX11/libGL are looked up at run
        # time, not linked.
        platform/glx.cpp
        platform/glx.h)
    # vlqt-glprobe (tools/glprobe.c): the OpenGL check under WSLg as a process of its own, next to libvlqt.so. Plain C,
    # no Qt; libX11/libGL are looked up at run time, not linked.
    enable_language(C)
    add_executable(vlqt-glprobe tools/glprobe.c)
    target_link_libraries(vlqt-glprobe PRIVATE ${CMAKE_DL_LIBS})
    set_target_properties(vlqt-glprobe PROPERTIES
        AUTOMOC OFF AUTOUIC OFF AUTORCC OFF
        RUNTIME_OUTPUT_DIRECTORY "${VLQT_OUT_DIR}")
endif()
set_target_properties(vlqt PROPERTIES
    RUNTIME_OUTPUT_DIRECTORY "${VLQT_OUT_DIR}"   # vlqt.dll
    LIBRARY_OUTPUT_DIRECTORY "${VLQT_OUT_DIR}"   # libvlqt.so
    PDB_OUTPUT_DIRECTORY "${VLQT_OUT_DIR}")

if(NOT WIN32)
    # Export only the VLQT_API functions (vlqt.h); the version script also hides template instantiations that
    # inherit default visibility from libstdc++/Qt headers.
    set_target_properties(vlqt PROPERTIES
        CXX_VISIBILITY_PRESET hidden
        VISIBILITY_INLINES_HIDDEN ON
        # Qt libs are deployed next to the .so (tools/deploy-linux.sh); CMake appends the Qt lib dir for builds in the tree.
        BUILD_RPATH "\$ORIGIN"
        INSTALL_RPATH "\$ORIGIN"
        LINK_DEPENDS "${CMAKE_CURRENT_SOURCE_DIR}/vlqt.map")
    target_link_options(vlqt PRIVATE
        "LINKER:--version-script=${CMAKE_CURRENT_SOURCE_DIR}/vlqt.map"
        "LINKER:--no-undefined")
endif()

# vlqt_testkit (testkit/testkit.h): the stand-in "Stride" D3D11 device of the SmokeTest's QtTexture tests. A library of its own,
# no Qt, next to vlqt.dll so the SmokeTest finds it; never packed (src/VL.Qt/VL.Qt.csproj excludes it). Windows only.
option(VLQT_BUILD_TESTKIT "Build vlqt_testkit, the stand-in D3D11 device of the SmokeTest (Windows only)" ON)
if(WIN32 AND VLQT_BUILD_TESTKIT)
    add_library(vlqt_testkit SHARED)
    target_sources(vlqt_testkit PRIVATE
        testkit/testkit.cpp
        testkit/testkit.h)
    target_compile_definitions(vlqt_testkit PRIVATE VLQT_TESTKIT_BUILD NOMINMAX WIN32_LEAN_AND_MEAN)
    target_link_libraries(vlqt_testkit PRIVATE d3d11 dxgi)
    set_target_properties(vlqt_testkit PROPERTIES
        AUTOMOC OFF AUTOUIC OFF AUTORCC OFF
        RUNTIME_OUTPUT_DIRECTORY "${VLQT_OUT_DIR}"   # vlqt_testkit.dll
        PDB_OUTPUT_DIRECTORY "${VLQT_OUT_DIR}")
endif()

# vlqt-axis-bench (bench/): standalone bench of animated variable-font axes for the rich-text plan; off by default, not part of vlqt.dll.
option(VLQT_BUILD_BENCH "Build vlqt-axis-bench, the bench of animated variable-font axes (bench/README.md)" OFF)
if(VLQT_BUILD_BENCH)
    add_subdirectory(bench)
endif()

# ShaderEffect: bundled shaders src/VL.Qt.Native/shaders/<name>.frag|.vert are baked at build time by qsb (Qt host
# tool, build-time only: qsb is never deployed or packed) into <out>/shaders/<name>.frag.qsb|.vert.qsb next to qml/.
# Targets: GLSL 100es/120/150 (OpenGL, GLES), HLSL 5.0 (D3D11), MSL 1.2 (Metal), plus SPIR-V (Vulkan) by default.
# Own custom commands instead of qt_add_shaders: that one embeds into a target's resources, we need loose files.
find_package(Qt6 REQUIRED COMPONENTS ShaderToolsTools)
file(GLOB _shader_srcs CONFIGURE_DEPENDS "${CMAKE_CURRENT_SOURCE_DIR}/shaders/*.frag" "${CMAKE_CURRENT_SOURCE_DIR}/shaders/*.vert")
set(_shader_outs "")
foreach(_src IN LISTS _shader_srcs)
    get_filename_component(_name "${_src}" NAME)
    set(_out "${VLQT_OUT_DIR}/shaders/${_name}.qsb")
    add_custom_command(OUTPUT "${_out}"
        COMMAND "${CMAKE_COMMAND}" -E make_directory "${VLQT_OUT_DIR}/shaders"
        COMMAND Qt6::qsb --glsl "100 es,120,150" --hlsl 50 --msl 12 -o "${_out}" "${_src}"
        DEPENDS "${_src}" Qt6::qsb
        COMMENT "qsb ${_name}"
        VERBATIM)
    list(APPEND _shader_outs "${_out}")
endforeach()
add_custom_target(vlqt_shaders ALL DEPENDS ${_shader_outs})

if(WIN32) # Qt deploy (Linux: tools/deploy-linux.sh)
# Deploy Qt DLLs, plugins/ and qml/ next to QtNative (LGPL: dynamic, unmodified).
# windeployqt scans the source folder qml/ and collects the QML modules its files import (qml/deploy.qml lists the ones
# no file imports).
# Own custom command (not POST_BUILD) so it also re-runs when a .qml file changes; the stamp lives in
# the build dir, build-native.ps1 deletes it to force a deploy (e.g. when qml/QtQuick/Effects is missing).
get_target_property(_qmake Qt6::qmake IMPORTED_LOCATION)
get_filename_component(_qtbin "${_qmake}" DIRECTORY)
set(_deploy_stamp "${CMAKE_CURRENT_BINARY_DIR}/windeployqt.stamp")
file(GLOB_RECURSE _qml_files CONFIGURE_DEPENDS "${CMAKE_CURRENT_SOURCE_DIR}/qml/*.qml")
add_custom_command(OUTPUT "${_deploy_stamp}"
    COMMAND "${_qtbin}/windeployqt.exe" --release
        --qmldir "${CMAKE_CURRENT_SOURCE_DIR}/qml"
        --dir "${VLQT_OUT_DIR}"
        --plugindir "${VLQT_OUT_DIR}/plugins"
        --qml-deploy-dir "${VLQT_OUT_DIR}/qml"
        --no-translations --no-opengl-sw --no-system-d3d-compiler --no-system-dxc-compiler
        --no-compiler-runtime
        "$<TARGET_FILE:vlqt>"
    COMMAND "${CMAKE_COMMAND}" -E touch "${_deploy_stamp}"
    DEPENDS vlqt ${_qml_files}
    COMMENT "windeployqt -> ${VLQT_OUT_DIR}"
    VERBATIM)
add_custom_target(vlqt_deploy ALL DEPENDS "${_deploy_stamp}")
endif() # WIN32
