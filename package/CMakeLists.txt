cmake_minimum_required(VERSION 3.20)
file(READ "${CMAKE_CURRENT_LIST_DIR}/../module.json" _module_json)
string(JSON _module_version GET "${_module_json}" version)
project(IcsH723Board VERSION ${_module_version} LANGUAGES NONE)

include(GNUInstallDirs)
include(CMakePackageConfigHelpers)
find_package(NuttxSDK 1 CONFIG REQUIRED)
nuttx_sdk_generate_package_registration(
  "${CMAKE_CURRENT_LIST_DIR}/../module.json"
  "${CMAKE_CURRENT_BINARY_DIR}/IcsH723BoardRegister.cmake")

set(_module_dir "${CMAKE_INSTALL_DATADIR}/nuttx/modules/ics-stm32h723zg")
set(_config_dir "${CMAKE_INSTALL_LIBDIR}/cmake/IcsH723Board")
install(DIRECTORY "${CMAKE_CURRENT_SOURCE_DIR}/../native"
                  "${CMAKE_CURRENT_SOURCE_DIR}/../configs"
                  "${CMAKE_CURRENT_SOURCE_DIR}/../toolchains"
        DESTINATION "${_module_dir}")
install(DIRECTORY "${CMAKE_CURRENT_SOURCE_DIR}/../devicetree"
        DESTINATION "${_module_dir}" FILES_MATCHING PATTERN "*.cs"
        PATTERN "bin" EXCLUDE PATTERN "obj" EXCLUDE)
install(FILES "${CMAKE_CURRENT_SOURCE_DIR}/../CMakeLists.txt"
              "${CMAKE_CURRENT_SOURCE_DIR}/../module.json"
        DESTINATION "${_module_dir}")
install(FILES "${CMAKE_CURRENT_BINARY_DIR}/IcsH723BoardRegister.cmake"
        DESTINATION "${_config_dir}")
configure_package_config_file(
  "${CMAKE_CURRENT_SOURCE_DIR}/IcsH723BoardConfig.cmake.in"
  "${CMAKE_CURRENT_BINARY_DIR}/install/IcsH723BoardConfig.cmake"
  INSTALL_DESTINATION "${_config_dir}")
write_basic_package_version_file(
  "${CMAKE_CURRENT_BINARY_DIR}/IcsH723BoardConfigVersion.cmake"
  VERSION "${PROJECT_VERSION}" COMPATIBILITY SameMajorVersion)
install(FILES "${CMAKE_CURRENT_BINARY_DIR}/install/IcsH723BoardConfig.cmake"
              "${CMAKE_CURRENT_BINARY_DIR}/IcsH723BoardConfigVersion.cmake"
        DESTINATION "${_config_dir}")
get_filename_component(_module_root "${CMAKE_CURRENT_SOURCE_DIR}/.." REALPATH)
configure_file("${CMAKE_CURRENT_SOURCE_DIR}/IcsH723BoardBuildConfig.cmake.in"
               "${CMAKE_CURRENT_BINARY_DIR}/IcsH723BoardConfig.cmake" @ONLY)
