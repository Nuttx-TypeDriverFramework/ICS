/* Ultra-thin board startup: triggers 6-stage Typed Platform Boot */
#include <nuttx/config.h>

#if defined(CONFIG_TYPED_DRIVER_FRAMEWORK) && \
    defined(CONFIG_BOARD_LATE_INITIALIZE)
#include <nuttx/board.h>
#include <nuttx/typed/platform.h>

#include <assert.h>
#include <syslog.h>

void board_late_initialize(void)
{
  os_result res = os_platform_boot(&g_os_platform_boot_desc,
                                   OS_DEADLINE_INFINITE);
  if (res.code != OS_OK)
    {
      syslog(LOG_ERR, "Typed platform boot failed: code=%lu domain=%lu\n",
             (unsigned long)res.code, (unsigned long)res.domain);
      PANIC();
    }
}
#endif
