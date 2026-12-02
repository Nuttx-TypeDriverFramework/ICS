# NuttX board build entry. Packaging lives in package/CMakeLists.txt.
if(NOT TARGET board)
  message(FATAL_ERROR "ICS H723 board requires the NuttX board target")
endif()
add_subdirectory(native/board)
