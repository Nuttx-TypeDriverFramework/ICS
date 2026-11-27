/* Ultra-thin board startup: Stage-0 DTB handoff -> Memory/MPU check -> 6-stage Typed Platform Boot -> Console handoff */
#include <nuttx/config.h>

#if defined(CONFIG_TYPED_DRIVER_FRAMEWORK) && \
    defined(CONFIG_BOARD_LATE_INITIALIZE)
#include <arch/chip/stm32h7_variant.h>
#include <nuttx/board.h>
#include <nuttx/typed/console.h>
#include <nuttx/typed/platform.h>

#include <assert.h>
#include <stdint.h>
#include <syslog.h>

void board_late_initialize(void)
{
  uint32_t max_bytes = 0u;
  uint32_t boot_flags = 0u;
  const uint8_t *dtb_blob;
  os_result res;

  dtb_blob = stm32h7_stage0_dtb_blob(&max_bytes, &boot_flags);
  if (boot_flags != 0u)
    {
      os_platform_note_boot_flags(boot_flags);
    }

  res = stm32h7_memory_initialize(&g_os_platform_boot_desc);
  if (res.code != OS_OK)
    {
      syslog(LOG_ERR,
             "Typed memory/MPU verification failed: code=%lu domain=%u\n",
             (unsigned long)res.code, (unsigned int)res.domain);
      PANIC();
    }

  res = os_platform_boot(dtb_blob, max_bytes, &g_os_platform_boot_desc);
  if (res.code != OS_OK)
    {
      syslog(LOG_ERR,
             "Typed platform boot failed: code=%lu domain=%u detail=%s\n",
             (unsigned long)res.code,
             (unsigned int)res.domain,
             os_platform_last_boot_error());
      PANIC();
    }

#if defined(CONFIG_DEV_CONSOLE)
  res = os_console_late_initialize();
  if (res.code != OS_OK)
    {
      syslog(LOG_ERR,
             "Typed console handoff failed: code=%lu domain=%u\n",
             (unsigned long)res.code, (unsigned int)res.domain);
      PANIC();
    }
#endif

  if ((os_platform_get_boot_flags() & OS_BOOT_FLAG_FALLBACK_DTB) != 0u)
    {
      if ((os_platform_get_boot_flags() &
           OS_BOOT_FLAG_FINGERPRINT_MISMATCH) != 0u)
        {
          syslog(LOG_WARNING,
                 "[TYPED-BOOT] NOTICE: External DTB fingerprint mismatch; "
                 "booted using embedded default DTB (%s).\n",
                 os_platform_board_name());
        }
      else
        {
          syslog(LOG_WARNING,
                 "[TYPED-BOOT] NOTICE: External DTB partition empty or invalid; "
                 "booted using embedded default DTB (%s).\n",
                 os_platform_board_name());
        }
    }
  else
    {
      syslog(LOG_INFO,
             "[TYPED-BOOT] Booted external DTB (%s, %llu Hz).\n",
             os_platform_board_name(),
             (unsigned long long)os_platform_system_clock_hz());
    }
}
#endif
