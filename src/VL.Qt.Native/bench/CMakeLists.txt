# vlqt-axis-bench: standalone bench of animated variable-font axes (rich-text plan, package 01). Included by the top-level
# CMakeLists.txt only with -DVLQT_BUILD_BENCH=ON. Not linked into vlqt.dll, never deployed to runtimes/, never packed.
# Build only this target (it does not need vlqt): cmake --build <dir> --target vlqt-axis-bench. See README.md.
qt_add_executable(vlqt-axis-bench axis_bench.cpp)
target_link_libraries(vlqt-axis-bench PRIVATE Qt6::Gui Qt6::GuiPrivate Qt6::Quick)
target_compile_definitions(vlqt-axis-bench PRIVATE VLQT_BENCH_ASSETS="${CMAKE_CURRENT_SOURCE_DIR}/assets")
set_target_properties(vlqt-axis-bench PROPERTIES
    WIN32_EXECUTABLE FALSE
    RUNTIME_OUTPUT_DIRECTORY "${CMAKE_BINARY_DIR}/bench")
if(WIN32)
    # Qt DLLs and the platform plugin next to the exe; the bench uses neither QML nor controls.
    get_target_property(_qmake_exe Qt6::qmake IMPORTED_LOCATION)
    get_filename_component(_qt_bin "${_qmake_exe}" DIRECTORY)
    add_custom_command(TARGET vlqt-axis-bench POST_BUILD
        COMMAND "${_qt_bin}/windeployqt.exe" --no-translations --no-compiler-runtime --no-system-d3d-compiler --no-opengl-sw
                --no-quick-import --skip-plugin-types qmltooling,tls,networkinformation,iconengines,imageformats,generic
                "$<TARGET_FILE:vlqt-axis-bench>"
        COMMENT "windeployqt vlqt-axis-bench"
        VERBATIM)
endif()
