/* Run the selected product after scheduler bring-up and before the app. */
#include <nuttx/config.h>

#if defined(CONFIG_TYPED_DRIVER_FRAMEWORK) && \
    defined(CONFIG_BOARD_LATE_INITIALIZE)
#include <nuttx/board.h>
#include <assert.h>
#include <stdint.h>
#include <syslog.h>

#include "generated_internal.h"

void board_late_initialize(void)
{
  os_deadline deadline = {UINT64_MAX};
  os_result result = os_generated_platform_boot(deadline);

  if (result.code != OS_OK)
    {
      syslog(LOG_ERR, "Selected platform boot failed: %lu\n",
             (unsigned long)result.code);
      PANIC();
    }
}
#endif
