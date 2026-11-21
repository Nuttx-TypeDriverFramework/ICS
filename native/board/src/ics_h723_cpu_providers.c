/* The selected H723 CPU clock is already boot-configured; its own executing
 * domain is always on while this provider can run. Neither is software-off. */
#include <nuttx/config.h>
#include <arch/chip/stm32h723_clock.h>
#include <arch/chip/stm32h7_clock.h>
#include <nuttx/arch.h>
#include <nuttx/typed/platform.h>
#include <nuttx/typed/platform_provider.h>
#include <arch/board/board.h>
#include <ics_h723_cpu_providers.h>

#include <stdbool.h>
#include <stdint.h>

#include "internal.h"
#include "resource_internal.h"

#define RESULT(c) ((os_result){(c), OS_DOMAIN_PLATFORM, 0, 0})
static bool g_cpu_clock_registered;
static bool g_cpu_power_registered;

static os_result cpu_clock_caps(os_provider *provider,
    os_clock_output_id output_id, os_clock_capabilities *out)
{
  if (os_provider_backend_context(provider) != &g_cpu_clock_registered ||
      output_id != DT_ICS_H723_CPU_CLOCK_OUTPUT_ID || out == NULL ||
      out->abi.abi_size < sizeof(*out) || out->abi.abi_major != 1)
    {
      return RESULT(OS_INVALID_ARGUMENT);
    }

  out->output_id = output_id;
  out->flags = OS_CLOCK_CAP_ALWAYS_ON | OS_CLOCK_CAP_SELF_STARTED |
               OS_CLOCK_CAP_FIXED_RATE;
  out->minimum_rate_hz = DT_ICS_H723_CPU_HZ;
  out->maximum_rate_hz = DT_ICS_H723_CPU_HZ;
  out->parents = NULL;
  out->parent_count = 0;
  out->apply_phase_mask = 0;
  return RESULT(OS_OK);
}

static os_result cpu_clock_observe(os_provider *provider,
    os_clock_output_id output_id, os_clock_observed *out)
{
  if (os_provider_backend_context(provider) != &g_cpu_clock_registered ||
      output_id != DT_ICS_H723_CPU_CLOCK_OUTPUT_ID || out == NULL ||
      out->abi.abi_size < sizeof(*out) || out->abi.abi_major != 1)
    {
      return RESULT(OS_INVALID_ARGUMENT);
    }

  out->output_id = output_id;
  out->source_output_id = 0;
  out->enabled = stm32h723_clock_matches_plan();
  out->ready = out->enabled;
  out->actual_hz = out->ready ? stm32h7_clock_core_hz() : 0;
  out->status = RESULT(OS_OK);
  out->reserved = 0;
  return RESULT(OS_OK);
}

static const os_clock_provider_ops g_cpu_clock_ops =
{
  .abi = {sizeof(os_clock_provider_ops), 1, 0},
  .get_capabilities = cpu_clock_caps,
  .observe = cpu_clock_observe
};

static os_result cpu_power_lifecycle(os_provider *provider)
{
  return os_provider_backend_context(provider) == &g_cpu_power_registered ?
         RESULT(OS_OK) : RESULT(OS_INVALID_ARGUMENT);
}

static os_result cpu_power_caps(os_provider *provider,
                                 os_power_domain_capabilities *out)
{
  if (os_provider_backend_context(provider) != &g_cpu_power_registered ||
      out == NULL || out->abi.abi_size < sizeof(*out) ||
      out->abi.abi_major != 1)
    {
      return RESULT(OS_INVALID_ARGUMENT);
    }

  out->state_mask = 1u << OS_POWER_ON;
  out->preserves_memory = 1;
  out->minimum_transition_ns = 0;
  return RESULT(OS_OK);
}

static os_result cpu_power_preflight(os_provider *provider,
                                      uint32_t state)
{
  if (os_provider_backend_context(provider) != &g_cpu_power_registered)
    {
      return RESULT(OS_INVALID_ARGUMENT);
    }

  return state == OS_POWER_ON && stm32h723_clock_matches_plan() ? RESULT(OS_OK) :
         RESULT(OS_UNSUPPORTED);
}

static os_result cpu_power_set_state(os_provider *provider,
    os_provider_transaction *transaction, uint32_t state,
    os_deadline deadline)
{
  os_result result;
  (void)deadline;
  if (state != OS_POWER_ON)
    {
      return RESULT(OS_UNSUPPORTED);
    }

  result = os_resource_transaction_validate_provider(transaction, provider,
      OS_RESOURCE_TX_ENABLE);
  if (result.code != OS_OK)
    {
      return result;
    }

  return cpu_power_preflight(provider, state);
}

static os_result cpu_power_observe(os_provider *provider,
                                    os_power_domain_observed *out)
{
  if (os_provider_backend_context(provider) != &g_cpu_power_registered ||
      out == NULL || out->abi.abi_size < sizeof(*out) ||
      out->abi.abi_major != 1)
    {
      return RESULT(OS_INVALID_ARGUMENT);
    }

  out->state = OS_POWER_ON;
  out->ready = stm32h723_clock_matches_plan();
  out->memory_preserved = out->ready;
  out->reserved = 0;
  out->status = out->ready ? RESULT(OS_OK) : RESULT(OS_UNAVAILABLE);
  out->reserved2 = 0;
  return RESULT(OS_OK);
}

static const os_power_domain_provider_ops g_cpu_power_ops =
{
  .lifecycle =
  {
    .abi = {sizeof(os_provider_lifecycle_ops), 1, 0},
    .initialize = cpu_power_lifecycle,
    .enable = cpu_power_lifecycle,
    .disable = cpu_power_lifecycle,
    .shutdown = cpu_power_lifecycle
  },
  .get_capabilities = cpu_power_caps,
  .preflight = cpu_power_preflight,
  .set_state = cpu_power_set_state,
  .observe = cpu_power_observe
};

os_result ics_h723_cpu_clock_provider_register(
    const os_platform_snapshot *snapshot, os_resource_id clock_id,
    os_provider **out)
{
  const os_clock_switch_plan *goal;
  const os_clock_output_desc *outputs;
  uint32_t count;
  os_result result;
  if (snapshot == NULL ||
      clock_id != DT_ICS_H723_CPU_CLOCK_RESOURCE_ID || out == NULL ||
      g_cpu_clock_registered)
    {
      return RESULT(OS_CONFIG_CONFLICT);
    }

  result = os_platform_snapshot_get_clock_plan(snapshot, clock_id, &goal);
  if (result.code != OS_OK)
    {
      return result;
    }

  result = os_typed_config_snapshot_clock_outputs_get(snapshot, goal,
                                                       &outputs, &count);
  if (result.code != OS_OK)
    {
      return result;
    }

  if (count != 1 || goal->resource_id != clock_id ||
      goal->source_output_id != 0 || goal->enabled != 1 ||
      outputs[0].output_id != DT_ICS_H723_CPU_CLOCK_OUTPUT_ID ||
      outputs[0].clock_id != clock_id || outputs[0].enabled != 1 ||
      outputs[0].desired_hz != DT_ICS_H723_CPU_HZ)
    {
      return RESULT(OS_CONFIG_CONFLICT);
    }

  result = os_clock_provider_register(goal, outputs, count,
                                      &g_cpu_clock_ops,
                                      &g_cpu_clock_registered, out);
  g_cpu_clock_registered = result.code == OS_OK;
  return result;
}

os_result ics_h723_cpu_power_provider_register(
    const os_platform_snapshot *snapshot, os_resource_id power_id,
    os_provider **out)
{
  const os_power_domain_descriptor *descriptor;
  os_result result;
  if (snapshot == NULL ||
      power_id != DT_ICS_H723_CPU_POWER_RESOURCE_ID || out == NULL ||
      g_cpu_power_registered)
    {
      return RESULT(OS_CONFIG_CONFLICT);
    }

  result = os_platform_snapshot_get_power(snapshot, power_id, &descriptor);
  if (result.code != OS_OK)
    {
      return result;
    }

  if (descriptor->resource_id != power_id ||
      descriptor->initial_state != OS_POWER_ON ||
      descriptor->parent_id != 0 || descriptor->regulator_id != 0)
    {
      return RESULT(OS_CONFIG_CONFLICT);
    }

  result = os_power_domain_provider_register(descriptor,
      &g_cpu_power_ops, &g_cpu_power_registered, out);
  g_cpu_power_registered = result.code == OS_OK;
  return result;
}
