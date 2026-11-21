/* Boot-only CPU clock transition from internal RAM. */
#include <nuttx/config.h>
#include <nuttx/arch.h>
#include <nuttx/typed/backend/arch_critical.h>
#include <nuttx/typed/types.h>
#include <ics_h723_critical.h>

#include <stdint.h>
#include <stdbool.h>
#include <time.h>

#include "nvic.h"
#include "arm_internal.h"
#include "resource_internal.h"

#define RESULT(c) ((os_result){(c), OS_DOMAIN_PLATFORM, 0, 0})

extern uint8_t __ics_flash_start[];
extern uint8_t __ics_flash_end[];
extern uint8_t __ics_internal_ram_start[];
extern uint8_t __ics_internal_ram_end[];

static uint8_t g_critical_identity;
static const os_arch_critical_ops g_critical_ops;

static os_result boot_clock_preflight(void *context,
    const os_arch_critical_plan *plan);
static os_result boot_clock_execute(void *context,
    const os_arch_critical_plan *plan, os_arch_critical_result *out);

static bool in_range(uintptr_t address, uintptr_t first, uintptr_t end)
{
  return address >= first && address < end;
}

static bool internal_context(void)
{
  uintptr_t sp;
  uintptr_t vector = getreg32(NVIC_VECTAB);
  uintptr_t flash_first = (uintptr_t)__ics_flash_start;
  uintptr_t flash_end = (uintptr_t)__ics_flash_end;
  uintptr_t ram_first = (uintptr_t)__ics_internal_ram_start;
  uintptr_t ram_end = (uintptr_t)__ics_internal_ram_end;
  uintptr_t preflight_code = (uintptr_t)boot_clock_preflight & ~(uintptr_t)1;
  uintptr_t execute_code = (uintptr_t)boot_clock_execute & ~(uintptr_t)1;

  __asm volatile ("mov %0, sp" : "=r" (sp));
  return sp >= ram_first + 1024 && sp < ram_end &&
         in_range((uintptr_t)&g_critical_identity, ram_first, ram_end) &&
         in_range((uintptr_t)&g_critical_ops, flash_first, flash_end) &&
         in_range(preflight_code, flash_first, flash_end) &&
         in_range(execute_code, flash_first, flash_end) &&
         (in_range(vector, flash_first, flash_end) ||
          in_range(vector, ram_first, ram_end));
}

static os_result boot_clock_preflight(void *context,
    const os_arch_critical_plan *plan)
{
  struct timespec now;
  if (context != &g_critical_identity || plan == NULL ||
      plan->abi.abi_size < sizeof(*plan) || plan->abi.abi_major != 1 ||
      plan->source_epoch != 0 || plan->cpu_mask != 1 ||
      plan->flags != 0 || plan->clock_count != 1 ||
      plan->clocks == NULL || plan->clocks[0] == NULL ||
      plan->memory_count != 0 || !internal_context())
    {
      return RESULT(OS_UNSUPPORTED);
    }

  if (clock_gettime(CLOCK_MONOTONIC, &now) < 0)
    {
      return RESULT(OS_UNAVAILABLE);
    }

  if (plan->deadline.monotonic_ns != UINT64_MAX &&
      (uint64_t)now.tv_sec * 1000000000ull + now.tv_nsec >=
        plan->deadline.monotonic_ns)
    {
      return RESULT(OS_TIMEOUT);
    }

  return RESULT(OS_OK);
}

static os_result boot_clock_execute(void *context,
    const os_arch_critical_plan *plan, os_arch_critical_result *out)
{
  os_result result;
  if (out == NULL || out->abi.abi_size < sizeof(*out) ||
      out->abi.abi_major != 1)
    {
      return RESULT(OS_INVALID_ARGUMENT);
    }

  result = boot_clock_preflight(context, plan);
  if (result.code == OS_OK)
    {
      /* The private Platform bridge supplies its verified BootBegin
       * transaction; this hook never casts the opaque prepared plan. */
      result = os_typed_clock_boot_apply_prepared(plan->clocks[0]);
    }

  out->result = result;
  out->last_completed_stage = result.code == OS_OK ? 4 : 0;
  out->memory_valid = 1; /* No memory step. */
  out->cpus_restored = 1; /* Single CPU was never stopped. */
  out->reserved = 0;
  return result;
}

static const os_arch_critical_ops g_critical_ops =
{
  .abi = {sizeof(os_arch_critical_ops), 1, 0},
  .preflight = boot_clock_preflight,
  .execute = boot_clock_execute
};

os_result ics_h723_critical_register(void)
{
  return os_arch_critical_register(&g_critical_ops, &g_critical_identity);
}
