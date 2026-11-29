get_filename_component(_board_native_dir "${CMAKE_CURRENT_LIST_DIR}" DIRECTORY)
target_include_directories(board PRIVATE
  "${_board_native_dir}/include")

if(NOT IS_ABSOLUTE "${NUTTX_MODULE_LINKER_SCRIPT}" OR
   NOT EXISTS "${NUTTX_MODULE_LINKER_SCRIPT}")
  message(FATAL_ERROR "Selected Board linker script is not pinned")
endif()

# The board linker script selects the reset wrapper `start` as the ELF entry
get_target_property(_h723_link_options nuttx LINK_OPTIONS)
list(REMOVE_ITEM _h723_link_options "-Wl,--entry=__start")
set_property(TARGET nuttx PROPERTY LINK_OPTIONS "${_h723_link_options}")
set_property(GLOBAL PROPERTY LD_SCRIPT "${NUTTX_MODULE_LINKER_SCRIPT}")
add_library(IcsH723Board::Native ALIAS board)
