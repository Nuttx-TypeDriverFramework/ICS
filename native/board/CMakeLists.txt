set(_board_src "${CMAKE_CURRENT_SOURCE_DIR}/src")
target_sources(board PRIVATE
  "${_board_src}/board_init.c")
set_source_files_properties("${_board_src}/board_init.c"
  TARGET_DIRECTORY board PROPERTIES
  COMPILE_OPTIONS "-Wall;-Wextra;-Werror")

target_include_directories(board PRIVATE
  "${CMAKE_CURRENT_LIST_DIR}/../include")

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
