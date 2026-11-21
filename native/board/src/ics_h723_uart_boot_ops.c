/* Selected manual UART Boot callbacks for the existing Core coordinator. */
#include <nuttx/typed/bsp.h>
#include <nuttx/typed/device.h>
#include <nuttx/typed/platform_provider.h>
#include <ics_h723_boot_ops.h>
#include <ics_h723_cpu_providers.h>
#include <ics_h723_critical.h>
#include <ics_h723_uart_private.h>

#include <stdint.h>

#include "config_coordinator.h"
#include "internal.h"
#include "arm_internal.h"

#define RESULT(c) ((os_result){(c), OS_DOMAIN_PLATFORM, 0, 0})
#define UART_BINDING_ID (OS_BINDING_FAMILY_BASE + OS_FAMILY_UART)

extern uint8_t __ics_internal_ram_start[];
extern uint8_t __ics_internal_ram_end[];
extern uint8_t __ram_end[];

static struct
{
  const os_platform_snapshot *snapshot;
  os_descriptor_id descriptor;
} g_boot;

static os_result boot_internal_memory(void *context)
{
  uintptr_t sp;
  uintptr_t first = (uintptr_t)__ics_internal_ram_start;
  uintptr_t end = (uintptr_t)__ics_internal_ram_end;
  if (context != &g_boot || first >= end || (uintptr_t)__ram_end != end)
    {
      return RESULT(OS_CONFIG_CONFLICT);
    }

  __asm volatile ("mov %0, sp" : "=r" (sp));
  return sp >= first + 1024u && sp < end &&
         (uintptr_t)&g_boot >= first && (uintptr_t)&g_boot < end ?
         RESULT(OS_OK) : RESULT(OS_UNAVAILABLE);
}

static os_result boot_register_providers(void *context)
{
  const os_platform_snapshot *snapshot;
  os_provider *provider;
  os_result result;
  if (context != &g_boot || g_boot.snapshot != NULL)
    {
      return RESULT(OS_CONFIG_CONFLICT);
    }

  result = os_typed_config_boot_candidate_snapshot(&snapshot);
  if (result.code != OS_OK)
    {
      return result;
    }
  result = os_typed_snapshot_retain(snapshot);
  if (result.code != OS_OK)
    {
      return result;
    }

  g_boot.snapshot = snapshot;
  result = ics_h723_critical_register();
  if (result.code == OS_OK)
    {
      result = ics_h723_cpu_clock_provider_register(snapshot,
          DT_ICS_H723_CPU_CLOCK_RESOURCE_ID, &provider);
    }
  if (result.code == OS_OK)
    {
      result = ics_h723_cpu_power_provider_register(snapshot,
          DT_ICS_H723_CPU_POWER_RESOURCE_ID, &provider);
    }
  if (result.code == OS_OK)
    {
      result = ics_h723_uart_register_providers(snapshot);
    }
  if (result.code != OS_OK)
    {
      g_boot.snapshot = NULL;
      if (os_platform_snapshot_release((os_platform_snapshot *)snapshot).code
          != OS_OK)
        {
          return RESULT(OS_PARTIAL_FAILURE);
        }
    }
  return result;
}

static os_result boot_register_uart(void *context)
{
  const os_platform_resource *resources;
  const os_platform_dependency *dependencies;
  const os_platform_device *devices;
  uint32_t resource_count;
  uint32_t dependency_count;
  uint32_t device_count;
  uint32_t i;
  os_result result;
  if (context != &g_boot || g_boot.snapshot == NULL || g_boot.descriptor != 0)
    {
      return RESULT(OS_CONFIG_CONFLICT);
    }
  result = os_typed_config_snapshot_tables(g_boot.snapshot, &resources,
      &resource_count, &dependencies, &dependency_count,
      &devices, &device_count);
  if (result.code != OS_OK)
    {
      return result;
    }
  (void)resources;
  (void)resource_count;
  (void)dependencies;
  (void)dependency_count;
  for (i = 0; i < device_count; i++)
    {
      if (devices[i].device_id != DT_ICS_H723_UART_DEVICE_ID)
        {
          continue;
        }
      if (!devices[i].enabled || devices[i].family_id != OS_FAMILY_UART ||
          devices[i].binding_id != UART_BINDING_ID ||
          devices[i].parent_device_id != 0 ||
          devices[i].descriptor_id == 0)
        {
          return RESULT(OS_CONFIG_CONFLICT);
        }
      result = ics_h723_uart_backend_register(devices[i].descriptor_id,
                                               g_boot.snapshot);
      if (result.code == OS_OK)
        {
          g_boot.descriptor = devices[i].descriptor_id;
        }
      return result;
    }
  return RESULT(OS_NOT_FOUND);
}

static const os_bsp_boot_ops g_boot_ops =
{
  .abi = { sizeof(os_bsp_boot_ops), 1u, 0u },
  .initialize_internal_memory = boot_internal_memory,
  .register_providers = boot_register_providers,
  .register_family_backends = boot_register_uart
};

os_result ics_h723_boot_ops_register(void)
{
  return os_bsp_register_boot_ops(&g_boot_ops, &g_boot);
}
