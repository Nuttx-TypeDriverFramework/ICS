/* Compiled bindings and the sole Boot entry for the selected C image. */
#include <nuttx/typed/bsp.h>
#include <nuttx/typed/platform.h>
#include <generated/typed/typed_source_projection.h>
#include <generated/typed/product_profile.h>
#include <ics_h723_boot_ops.h>
#include "manual_platform.h"

#include <stdint.h>
#include <stdbool.h>
#include <string.h>

#include <drivers/typed/config/config_coordinator.h>
#include <drivers/typed/config/internal.h>
#include <drivers/typed/core/internal.h>
#include <drivers/typed/core/registry_epoch.h>

#define RESULT(c) ((os_result){(c), OS_DOMAIN_PLATFORM, 0, 0})
#define UART_TRANSPORT_BINDING (OS_BINDING_SUBBINDING_BASE + \
    OS_FAMILY_UART * OS_BINDING_FAMILY_STRIDE + \
    OS_BINDING_TRANSPORT_POLICY_LOCAL_ID)

extern const os_platform_description *const os_generated_platform_description;

static bool selected_core_binding(uint32_t binding_id)
{
  return binding_id == ICS_H723_UART_BINDING_ID ||
         binding_id == UART_TRANSPORT_BINDING ||
         binding_id == OS_BINDING_CLOCK_PLAN ||
         binding_id == OS_BINDING_CLOCK_OUTPUT ||
         binding_id == OS_BINDING_POWER_DOMAIN ||
         binding_id == OS_BINDING_PIN_STATE ||
         binding_id == OS_BINDING_IRQ ||
         binding_id == OS_BINDING_DMA_ROUTE;
}

os_result os_platform_binding_get(uint32_t binding_id,
                                  os_platform_binding_entry *out)
{
  const struct os_typed_source_root *root = NULL;
  uint32_t kind;
  uint16_t major;
  uint16_t minor;
  uint32_t i;
  os_result result;
  if (out == NULL)
    {
      return RESULT(OS_INVALID_ARGUMENT);
    }
  if (out->abi.abi_size < sizeof(*out) || out->abi.abi_major != 1u)
    {
      return RESULT(OS_VERSION_MISMATCH);
    }
  if (!selected_core_binding(binding_id))
    {
      return RESULT(OS_NOT_FOUND);
    }
  result = os_typed_generated_root_binding_info(binding_id, &kind,
                                                 &major, &minor);
  if (result.code != OS_OK)
    {
      return result;
    }
  for (i = 0; i < os_typed_source_root_count; i++)
    {
      if (os_typed_source_roots[i].binding_id == binding_id &&
          os_typed_source_roots[i].option_kind == kind)
        {
          root = &os_typed_source_roots[i];
          break;
        }
    }
  if (root == NULL || root->view_size == 0 || root->view_alignment == 0)
    {
      return RESULT(OS_CONFIG_CONFLICT);
    }

  memset(out, 0, sizeof(*out));
  out->abi.abi_size = sizeof(*out);
  out->abi.abi_major = 1u;
  out->binding_id = binding_id;
  out->family_id = binding_id == ICS_H723_UART_BINDING_ID ||
                   binding_id == UART_TRANSPORT_BINDING ?
                   OS_FAMILY_UART : OS_FAMILY_NONE;
  out->binding_major = major;
  out->binding_minor = minor;
  out->record_size = root->view_size;
  out->record_alignment = root->view_alignment;
  out->option_kind = kind;
  out->projection_record_count = os_typed_source_record_count;
  out->projection_field_count = os_typed_source_field_count;
  return RESULT(OS_OK);
}

os_result os_generated_platform_instances_register(
    const os_platform_snapshot *snapshot)
{
  const os_platform_resource *resources;
  const os_platform_dependency *dependencies;
  const os_platform_device *devices;
  const char *path;
  const char *const *aliases;
  struct os_typed_registry_instance instance;
  uint32_t resource_count;
  uint32_t dependency_count;
  uint32_t device_count;
  uint32_t alias_count;
  uint32_t rom_count;
  uint32_t uart_count = 0;
  uint32_t i;
  os_result result = os_typed_config_snapshot_tables(snapshot, &resources,
      &resource_count, &dependencies, &dependency_count,
      &devices, &device_count);
  if (result.code != OS_OK || device_count != 4u)
    {
      return result.code == OS_OK ? RESULT(OS_CONFIG_CONFLICT) : result;
    }
  (void)resources;
  (void)resource_count;
  (void)dependencies;
  (void)dependency_count;

  for (i = 0; i < device_count; i++)
    {
      if (!devices[i].enabled || devices[i].parent_device_id != 0)
        {
          return RESULT(OS_CONFIG_CONFLICT);
        }
      if (devices[i].family_id == OS_FAMILY_NONE)
        {
          if (devices[i].binding_id != 0 ||
              devices[i].device_id == DT_ICS_H723_UART_DEVICE_ID)
            {
              return RESULT(OS_CONFIG_CONFLICT);
            }
        }
      else if (devices[i].family_id == OS_FAMILY_UART &&
               devices[i].device_id == DT_ICS_H723_UART_DEVICE_ID &&
               devices[i].descriptor_id == DT_ICS_H723_UART_DESCRIPTOR_ID &&
               devices[i].binding_id == ICS_H723_UART_BINDING_ID)
        {
          uart_count++;
        }
      else
        {
          return RESULT(OS_CONFIG_CONFLICT);
        }
      result = os_typed_config_snapshot_string(snapshot, devices[i].path,
                                                &path);
      if (result.code != OS_OK ||
          (devices[i].family_id == OS_FAMILY_UART &&
           strcmp(path, DT_ICS_H723_UART_PATH) != 0))
        {
          return result.code == OS_OK ? RESULT(OS_CONFIG_CONFLICT) : result;
        }
      result = os_typed_config_snapshot_alias_paths(snapshot,
          devices[i].device_id, &aliases, &alias_count);
      if (result.code != OS_OK)
        {
          return result;
        }

      memset(&instance, 0, sizeof(instance));
      instance.device_id = devices[i].device_id;
      instance.generation = 1u;
      instance.descriptor_id = devices[i].descriptor_id;
      instance.family_id = devices[i].family_id;
      instance.binding_id = devices[i].binding_id;
      instance.role = devices[i].family_id == OS_FAMILY_NONE ?
                      OS_DEVICE_ROLE_PROVIDER : OS_DEVICE_ROLE_PRIMARY;
      instance.state = OS_DEVICE_STATE_REGISTERED;
      instance.path = path;
      instance.aliases = aliases;
      instance.alias_count = alias_count;
      result = os_typed_config_snapshot_interfaces_get(snapshot,
          instance.descriptor_id, &instance.interfaces,
          &instance.interface_count, &instance.template_rows, &rom_count);
      if (result.code != OS_OK || instance.template_rows == NULL ||
          rom_count == 0 ||
          (devices[i].family_id == OS_FAMILY_NONE ?
           instance.interface_count != 0 : instance.interface_count == 0))
        {
          return result.code == OS_OK ? RESULT(OS_CONFIG_CONFLICT) : result;
        }
      result = os_typed_registry_register_static(&instance, snapshot);
      if (result.code != OS_OK)
        {
          return result;
        }
    }
  return uart_count == 1u ? RESULT(OS_OK) : RESULT(OS_CONFIG_CONFLICT);
}

os_result os_generated_platform_registered_states(
    const os_platform_snapshot *snapshot, os_registry_publish_state *rows,
    uint32_t capacity, uint32_t *count)
{
  const os_platform_resource *resources;
  const os_platform_dependency *dependencies;
  const os_platform_device *devices;
  uint32_t resource_count;
  uint32_t dependency_count;
  uint32_t device_count;
  uint32_t i;
  bool boot_only_published;
  os_result result;
  if (snapshot == NULL || rows == NULL || count == NULL)
    {
      return RESULT(OS_INVALID_ARGUMENT);
    }
  result = os_typed_config_snapshot_tables(snapshot, &resources,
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
  if (device_count != 4u || capacity < device_count)
    {
      return RESULT(OS_CONFIG_CONFLICT);
    }
  /* BootReady is only a candidate until its resource Verify and final
   * publication succeed; this static bundle has one two-phase Boot. */
  boot_only_published = os_typed_registry_published_epoch() != 0;
  for (i = 0; i < device_count; i++)
    {
      if (!devices[i].enabled)
        {
          return RESULT(OS_CONFIG_CONFLICT);
        }
      rows[i].device_id = devices[i].device_id;
      rows[i].state = boot_only_published &&
          devices[i].device_id == DT_ICS_H723_UART_DEVICE_ID ?
          OS_DEVICE_STATE_READY : OS_DEVICE_STATE_REGISTERED;
      rows[i].reserved = 0u;
      rows[i].reason = RESULT(OS_OK);
    }
  *count = device_count;
  return RESULT(OS_OK);
}

os_result os_generated_platform_boot(os_deadline deadline)
{
  os_platform_snapshot *snapshot = NULL;
  os_result result = os_platform_description_load_static(
      os_generated_platform_description,
      os_generated_platform_description->total_size, &snapshot);
  if (result.code != OS_OK)
    {
      return result;
    }
  result = ics_h723_boot_ops_register();
  if (result.code == OS_OK)
    {
      result = os_typed_config_boot_start(snapshot, deadline);
    }
  os_result released = os_platform_snapshot_release(snapshot);
  return result.code == OS_OK ? released : result;
}

