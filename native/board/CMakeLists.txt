set(_board_src "${CMAKE_CURRENT_SOURCE_DIR}/src")
target_sources(board PRIVATE
  "${_board_src}/ics_h723_clock_plan.c"
  "${_board_src}/ics_h723_report.c"
  "${_board_src}/ics_h723_critical.c"
  "${_board_src}/ics_h723_typed_startup.c"
  "${_board_src}/ics_h723_cpu_providers.c"
  "${_board_src}/ics_h723_fatal.c"
  "${_board_src}/ics_h723_uart_boot_ops.c"
  "${_board_src}/ics_h723_uart_providers.c")
get_filename_component(_h723_hal_root
  "${NUTTX_MODULE_SOC_SOURCE_ROOT}/../../hal" REALPATH)
target_include_directories(board PRIVATE
  "${CMAKE_CURRENT_LIST_DIR}/../include"
  "${NUTTX_DIR}/drivers/typed/config"
  "${NUTTX_DIR}/drivers/typed/platform"
  "${NUTTX_DIR}/drivers/typed/providers"
  "${NUTTX_DIR}/mm/mm_heap"
  "${NUTTX_DIR}/arch/arm/src/armv7-m"
  "${NUTTX_MODULE_SOC_SOURCE_ROOT}/typed"
  "${_h723_hal_root}/STM32H7xx_HAL_Driver/Inc"
  "${_h723_hal_root}/CMSIS/Core/Include"
  "${_h723_hal_root}/CMSIS/Device/ST/STM32H7xx/Include")
if(NUTTX_SELECTED_MANUAL_CONFIG)
  set_source_files_properties("${NUTTX_SELECTED_MANUAL_CONFIG}/platform-description.c"
    TARGET_DIRECTORY nuttx PROPERTIES INCLUDE_DIRECTORIES
    "${_h723_hal_root}/CMSIS/Core/Include;${_h723_hal_root}/CMSIS/Device/ST/STM32H7xx/Include")
endif()
set_source_files_properties("${_board_src}/ics_h723_clock_plan.c"
  "${_board_src}/ics_h723_cpu_providers.c"
  "${_board_src}/ics_h723_uart_providers.c"
  TARGET_DIRECTORY board PROPERTIES
  COMPILE_DEFINITIONS "STM32H723xx;USE_HAL_DRIVER")
if(NOT IS_ABSOLUTE "${NUTTX_MODULE_LINKER_SCRIPT}" OR
   NOT EXISTS "${NUTTX_MODULE_LINKER_SCRIPT}")
  message(FATAL_ERROR "Selected Board linker script is not pinned")
endif()
set_property(GLOBAL PROPERTY LD_SCRIPT "${NUTTX_MODULE_LINKER_SCRIPT}")
add_library(IcsH723Board::Native ALIAS board)
