nuttx_add_application(
  NAME my_product
  SRCS "${CMAKE_CURRENT_SOURCE_DIR}/app_main.c"
  STACKSIZE 4096
  PRIORITY 100
  COMPILE_FLAGS -Wall -Wextra -Werror)
