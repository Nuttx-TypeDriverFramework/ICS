cmake_minimum_required(VERSION 3.20)
project(MyProduct LANGUAGES NONE)

if(NOT DEFINED NUTTX_DIR OR NOT EXISTS "${NUTTX_DIR}/cmake/nuttx_module_sdk.cmake")
  find_program(_dotnet dotnet REQUIRED)
  set(_bootstrap_inputs "${CMAKE_BINARY_DIR}/csconfig/msbuild-bootstrap.json")
  execute_process(
    COMMAND "${_dotnet}" build "${CMAKE_CURRENT_SOURCE_DIR}/MyProduct.csproj"
            --artifacts-path "${CMAKE_BINARY_DIR}/board-artifacts"
            -t:ExportNuttxInputs
            "-p:NuttxInputsOut=${_bootstrap_inputs}"
            --nologo -v:q
    WORKING_DIRECTORY "${CMAKE_CURRENT_SOURCE_DIR}"
    ENCODING UTF-8
    COMMAND_ERROR_IS_FATAL ANY)
  file(READ "${_bootstrap_inputs}" _raw_json)
  string(JSON _mod_len LENGTH "${_raw_json}" modules)
  set(_found_nuttx_dir "")
  if(_mod_len GREATER 0)
    math(EXPR _mod_last "${_mod_len} - 1")
    foreach(_i RANGE 0 ${_mod_last})
      string(JSON _kind GET "${_raw_json}" modules ${_i} kind)
      if(_kind STREQUAL "kernel")
        string(JSON _found_nuttx_dir GET "${_raw_json}" modules ${_i} root)
        break()
      endif()
    endforeach()
  endif()
  if(NOT _found_nuttx_dir)
    message(FATAL_ERROR "NuttX.kernel package root not found in MyProduct.csproj")
  endif()
  file(TO_CMAKE_PATH "${_found_nuttx_dir}" _found_nuttx_dir)
  set(NUTTX_DIR "${_found_nuttx_dir}" CACHE PATH "NuttX kernel root directory" FORCE)
else()
  file(TO_CMAKE_PATH "${NUTTX_DIR}" NUTTX_DIR)
endif()

include("${NUTTX_DIR}/cmake/nuttx_module_sdk.cmake")

nuttx_add_project_firmware(
  BOARD_PROJECT MyProduct.csproj
  LINKER_SCRIPT flash.ld
  DEFAULT_CONFIG default.csconfig
  APP_DIR app)
