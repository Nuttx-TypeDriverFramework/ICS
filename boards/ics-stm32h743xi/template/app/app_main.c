#include <nuttx/config.h>
#include <stdio.h>

#include <generated/typed/devices.h>
#include <generated/typed/sdk_versions.h>

int my_product_main(int argc, char *argv[])
{
  (void)argc;
  (void)argv;

  printf("MyProduct firmware online (compiler: %s, modules: %u)\n",
         NUTTX_SDK_COMPILER_VERSION,
         (unsigned int)NUTTX_SDK_MODULE_VERSION_COUNT);
  return 0;
}
