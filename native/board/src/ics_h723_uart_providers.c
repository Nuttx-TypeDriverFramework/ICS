/* Board-owned USART1 clock, PA9/PA10 pins and NVIC resource providers. */
#include <nuttx/config.h>
#include <nuttx/arch.h>
#include <nuttx/irq.h>
#include <nuttx/typed/platform_provider.h>
#include <arch/board/board.h>
#include <arch/chip/stm32h7_uart_typed.h>
#include <arch/chip/stm32h7_uart_early.h>
#include <arch/chip/stm32h7_typed_cache.h>
#include <ics_h723_uart_private.h>
#include <ics_h723_cpu_providers.h>

#include <stdbool.h>
#include <stdint.h>

#include "config_coordinator.h"
#include "drivers/typed/config/internal.h"
#include "resource_internal.h"
#include "stm32h7xx_hal.h"
#include "stm32h7xx_ll_gpio.h"
#include <arch/chip/stm32h723_clock.h>

#define RESULT(c) ((os_result){(c), OS_DOMAIN_PLATFORM, 0, 0})

static bool g_clock_registered;
static bool g_pin_registered;
static bool g_irq_registered;
static bool g_irq_attached;
static os_irq_kernel_handler g_kernel_handler;
static os_irq_context *g_kernel_context;
static const os_clock_output_id g_uart_clock_parent[] =
  {DT_ICS_H723_CPU_CLOCK_OUTPUT_ID};

os_result ics_h723_uart_clock_observe(uint64_t *actual_hz)
{
  uint32_t hz;
  if (actual_hz == NULL)
    {
      return RESULT(OS_INVALID_ARGUMENT);
    }

  *actual_hz = 0;
  hz = stm32h723_clock_usart1_hz();
  if (hz != DT_ICS_H723_USART1_KERNEL_HZ)
    {
      return RESULT(OS_UNAVAILABLE);
    }

  *actual_hz = hz;
  return RESULT(OS_OK);
}

static os_result clock_caps(os_provider *provider,
                            os_clock_output_id id,
                            os_clock_capabilities *out)
{
  if (os_provider_backend_context(provider) != &g_clock_registered ||
      id != DT_ICS_H723_UART_CLOCK_OUTPUT_ID || out == NULL ||
      out->abi.abi_size < sizeof(*out) || out->abi.abi_major != 1)
    {
      return RESULT(OS_INVALID_ARGUMENT);
    }

  out->output_id = id;
  out->flags = OS_CLOCK_CAP_ALWAYS_ON | OS_CLOCK_CAP_SELF_STARTED |
               OS_CLOCK_CAP_FIXED_RATE;
  out->minimum_rate_hz = DT_ICS_H723_USART1_KERNEL_HZ;
  out->maximum_rate_hz = DT_ICS_H723_USART1_KERNEL_HZ;
  out->parents = g_uart_clock_parent;
  out->parent_count = 1;
  out->apply_phase_mask = 0;
  return RESULT(OS_OK);
}

static os_result clock_observe(os_provider *provider,
                               os_clock_output_id id,
                               os_clock_observed *out)
{
  os_result result;
  uint64_t hz;
  if (os_provider_backend_context(provider) != &g_clock_registered ||
      id != DT_ICS_H723_UART_CLOCK_OUTPUT_ID || out == NULL ||
      out->abi.abi_size < sizeof(*out) || out->abi.abi_major != 1)
    {
      return RESULT(OS_INVALID_ARGUMENT);
    }

  result = ics_h723_uart_clock_observe(&hz);
  out->output_id = id;
  out->source_output_id = DT_ICS_H723_CPU_CLOCK_OUTPUT_ID;
  out->actual_hz = result.code == OS_OK ? hz : 0;
  out->enabled = result.code == OS_OK;
  out->ready = out->enabled;
  out->reserved = 0;
  out->status = result;
  return RESULT(OS_OK);
}

static const os_clock_provider_ops g_clock_ops =
{
  .abi = {sizeof(os_clock_provider_ops), 1, 0},
  .get_capabilities = clock_caps,
  .observe = clock_observe
};

static bool pin_setting_matches(const os_pin_setting *pin, uint32_t identity)
{
  return pin->pin_id == identity &&
         pin->function_id == DT_ICS_H723_UART_PIN_FUNCTION_ID &&
         pin->pull == DT_ICS_H723_UART_PIN_PULL &&
         pin->drive == DT_ICS_H723_UART_PIN_DRIVE &&
         pin->slew_id == DT_ICS_H723_UART_PIN_SLEW_ID &&
         pin->output_initial == 0 && pin->flags == 0 && pin->reserved == 0;
}

static bool pin_goal_matches(const os_pin_state_descriptor *goal)
{
  return goal != NULL && goal->pins != NULL &&
         goal->resource_id == DT_ICS_H723_UART_PIN_RESOURCE_ID &&
         goal->state == OS_PIN_STATE_ACTIVE &&
         goal->shared_identical == 0 && goal->pin_count == 2 &&
         pin_setting_matches(&goal->pins[0], DT_ICS_H723_UART_TX_PIN_ID) &&
         pin_setting_matches(&goal->pins[1], DT_ICS_H723_UART_RX_PIN_ID);
}

static os_result pin_lifecycle(os_provider *provider)
{
  return os_provider_backend_context(provider) == &g_pin_registered ?
         RESULT(OS_OK) : RESULT(OS_INVALID_ARGUMENT);
}

static os_result pin_disable(os_provider *provider)
{
  if (pin_lifecycle(provider).code != OS_OK)
    {
      return RESULT(OS_INVALID_ARGUMENT);
    }

  stm32h7_uart_early_release();
  HAL_GPIO_DeInit(DT_ICS_H723_UART_GPIO_PORT,
                  DT_ICS_H723_UART_TX_MASK | DT_ICS_H723_UART_RX_MASK);
  return ics_h723_uart_pins_observed() ? RESULT(OS_IO_ERROR) :
         RESULT(OS_OK);
}

static os_result pin_caps(os_provider *provider, os_pin_capabilities *out)
{
  if (pin_lifecycle(provider).code != OS_OK || out == NULL ||
      out->abi.abi_size < sizeof(*out) || out->abi.abi_major != 1)
    {
      return RESULT(OS_INVALID_ARGUMENT);
    }

  out->supports_readback = 1;
  out->supports_sleep = 0;
  out->maximum_pin_count = 2;
  out->reserved = 0;
  return RESULT(OS_OK);
}

static os_result pin_preflight(os_provider *provider,
                               const os_pin_state_descriptor *goal)
{
  return pin_lifecycle(provider).code == OS_OK && pin_goal_matches(goal) ?
         RESULT(OS_OK) : RESULT(OS_CONFIG_CONFLICT);
}

void ics_h723_uart_configure_pins(uint32_t mask)
{
  GPIO_InitTypeDef pins =
  {
    .Pin = mask,
    .Mode = DT_ICS_H723_UART_HAL_MODE,
    .Pull = DT_ICS_H723_UART_HAL_PULL,
    .Speed = DT_ICS_H723_UART_HAL_SPEED,
    .Alternate = DT_ICS_H723_UART_HAL_AF
  };

  DT_ICS_H723_UART_GPIO_CLOCK_ENABLE();
  HAL_GPIO_Init(DT_ICS_H723_UART_GPIO_PORT, &pins);
}

static os_result pin_apply(os_provider *provider,
                           os_provider_transaction *transaction,
                           const os_pin_state_descriptor *goal)
{
  os_result result = os_resource_transaction_validate_provider(transaction,
      provider, OS_RESOURCE_TX_ENABLE);
  if (result.code != OS_OK)
    {
      return result;
    }

  result = pin_preflight(provider, goal);
  if (result.code != OS_OK)
    {
      return result;
    }

  stm32h7_uart_early_release();
  ics_h723_uart_configure_pins(DT_ICS_H723_UART_TX_MASK |
                               DT_ICS_H723_UART_RX_MASK);

  return ics_h723_uart_pins_observed() ? RESULT(OS_OK) :
         RESULT(OS_IO_ERROR);
}

bool ics_h723_uart_pins_observed(void)
{
  const uint32_t pins[] = {DT_ICS_H723_UART_TX_MASK,
                           DT_ICS_H723_UART_RX_MASK};
  GPIO_TypeDef *port = DT_ICS_H723_UART_GPIO_PORT;
  uint32_t i;
  if (!DT_ICS_H723_UART_GPIO_CLOCK_ENABLED())
    {
      return false;
    }

  for (i = 0; i < 2; i++)
    {
      if (LL_GPIO_GetPinMode(port, pins[i]) != DT_ICS_H723_UART_LL_MODE ||
          LL_GPIO_GetAFPin_8_15(port, pins[i]) != DT_ICS_H723_UART_LL_AF ||
          LL_GPIO_GetPinPull(port, pins[i]) != DT_ICS_H723_UART_LL_PULL ||
          LL_GPIO_GetPinSpeed(port, pins[i]) != DT_ICS_H723_UART_LL_SPEED ||
          LL_GPIO_GetPinOutputType(port, pins[i]) != DT_ICS_H723_UART_LL_OUTPUT)
        {
          return false;
        }
    }

  return true;
}

static os_result pin_observe(os_provider *provider, os_pin_observed *out)
{
  if (pin_lifecycle(provider).code != OS_OK || out == NULL ||
      out->abi.abi_size < sizeof(*out) || out->abi.abi_major != 1)
    {
      return RESULT(OS_INVALID_ARGUMENT);
    }

  out->state = OS_PIN_STATE_ACTIVE;
  out->verified = ics_h723_uart_pins_observed();
  out->status = out->verified ? RESULT(OS_OK) : RESULT(OS_UNAVAILABLE);
  out->reserved = 0;
  return RESULT(OS_OK);
}

static const os_pin_provider_ops g_pin_ops =
{
  .lifecycle =
  {
    .abi = {sizeof(os_provider_lifecycle_ops), 1, 0},
    .initialize = pin_lifecycle,
    .enable = pin_lifecycle,
    .disable = pin_disable,
    .shutdown = pin_disable
  },
  .get_capabilities = pin_caps,
  .preflight = pin_preflight,
  .apply = pin_apply,
  .observe = pin_observe
};

static int uart_irq_dispatch(int irq, void *context, void *arg)
{
  int result = stm32h7_uart_typed_isr(irq, context, arg);
  if (g_kernel_handler != NULL)
    {
      g_kernel_handler(g_kernel_context);
    }

  return result;
}

static os_result irq_lifecycle(os_provider *provider)
{
  return os_provider_backend_context(provider) == &g_irq_registered &&
         g_irq_attached ? RESULT(OS_OK) : RESULT(OS_UNAVAILABLE);
}

static os_result irq_caps(os_provider *provider, os_irq_capabilities *out)
{
  if (irq_lifecycle(provider).code != OS_OK || out == NULL ||
      out->abi.abi_size < sizeof(*out) || out->abi.abi_major != 1)
    {
      return RESULT(OS_INVALID_ARGUMENT);
    }

  out->priority_count = 256;
  out->cpu_count = 1;
  out->trigger_mask = 1u << (OS_IRQ_LEVEL_HIGH - 1u);
  out->supports_shared = 0;
  return RESULT(OS_OK);
}

static os_result irq_bind(os_provider *provider,
                          os_provider_transaction *transaction,
                          const os_irq_descriptor *descriptor,
                          os_irq_kernel_handler handler,
                          os_irq_context *context)
{
  if (irq_lifecycle(provider).code != OS_OK || handler == NULL ||
      context == NULL || descriptor == NULL ||
      descriptor->resource_id != DT_ICS_H723_UART_IRQ_RESOURCE_ID ||
      descriptor->interrupt_id != DT_ICS_H723_UART_IRQ_NUMBER ||
      g_kernel_handler != NULL)
    {
      return RESULT(OS_CONFIG_CONFLICT);
    }

  if (os_resource_transaction_validate_provider(transaction, provider,
      OS_RESOURCE_TX_ENABLE).code != OS_OK)
    {
      return RESULT(OS_INVALID_CONTEXT);
    }

  g_kernel_context = context;
  g_kernel_handler = handler;
  return RESULT(OS_OK);
}

static os_result irq_mask(os_provider *provider,
                          os_provider_transaction *transaction)
{
  if (irq_lifecycle(provider).code != OS_OK ||
      os_resource_transaction_validate_provider(transaction, provider,
          OS_RESOURCE_TX_DISABLE).code != OS_OK)
    {
      return RESULT(OS_INVALID_CONTEXT);
    }

  HAL_NVIC_DisableIRQ(DT_ICS_H723_UART_IRQN);
  if (stm32h7_uart_typed_irq_idle())
    {
      HAL_NVIC_ClearPendingIRQ(DT_ICS_H723_UART_IRQN);
    }
  return RESULT(OS_OK);
}

static os_result irq_unmask(os_provider *provider,
                            os_provider_transaction *transaction)
{
  if (irq_lifecycle(provider).code != OS_OK ||
      os_resource_transaction_validate_provider(transaction, provider,
          OS_RESOURCE_TX_ENABLE).code != OS_OK)
    {
      return RESULT(OS_INVALID_CONTEXT);
    }

  HAL_NVIC_EnableIRQ(DT_ICS_H723_UART_IRQN);
  return RESULT(OS_OK);
}

static os_result irq_drain(os_provider *provider, os_deadline deadline)
{
  (void)deadline;
  if (irq_lifecycle(provider).code != OS_OK)
    {
      return RESULT(OS_INVALID_CONTEXT);
    }

  return stm32h7_uart_typed_irq_idle() &&
         HAL_NVIC_GetPendingIRQ(DT_ICS_H723_UART_IRQN) == 0 ?
         RESULT(OS_OK) : RESULT(OS_BUSY);
}

static os_result irq_observe(os_provider *provider, os_irq_observed *out)
{
  if (irq_lifecycle(provider).code != OS_OK || out == NULL ||
      out->abi.abi_size < sizeof(*out) || out->abi.abi_major != 1)
    {
      return RESULT(OS_INVALID_ARGUMENT);
    }

  out->enabled = NVIC_GetEnableIRQ(DT_ICS_H723_UART_IRQN) != 0;
  out->active_handlers = g_irq_attached;
  out->pending = HAL_NVIC_GetPendingIRQ(DT_ICS_H723_UART_IRQN) != 0;
  out->priority = NVIC_GetPriority(DT_ICS_H723_UART_IRQN) <<
                  (8u - __NVIC_PRIO_BITS);
  out->status = out->priority == DT_ICS_H723_UART_IRQ_PRIORITY ?
                RESULT(OS_OK) : RESULT(OS_UNAVAILABLE);
  out->reserved = 0;
  return RESULT(OS_OK);
}

static const os_irq_provider_ops g_irq_ops =
{
  .lifecycle =
  {
    .abi = {sizeof(os_provider_lifecycle_ops), 1, 0},
    .initialize = irq_lifecycle,
    .enable = irq_lifecycle,
    .disable = irq_lifecycle,
    .shutdown = irq_lifecycle
  },
  .get_capabilities = irq_caps,
  .bind = irq_bind,
  .mask = irq_mask,
  .unmask = irq_unmask,
  .drain = irq_drain,
  .observe = irq_observe
};

os_result ics_h723_uart_register_providers(
    const os_platform_snapshot *snapshot)
{
  const os_clock_switch_plan *clock_plan;
  const os_clock_output_desc *clock_outputs;
  const os_pin_state_descriptor *pin_active;
  const os_irq_descriptor *irq;
  os_provider *registered;
  uint32_t output_count;
  os_result result;

  if (snapshot == NULL || g_clock_registered || g_pin_registered ||
      g_irq_registered || g_irq_attached)
    {
      return RESULT(OS_CONFIG_CONFLICT);
    }

  if (!stm32h7_cache_hooks_registered())
    {
      result = stm32h7_register_cache_hooks();
      if (result.code != OS_OK)
        {
          return result;
        }
    }

  result = os_platform_snapshot_get_clock_plan(snapshot,
      DT_ICS_H723_UART_CLOCK_RESOURCE_ID, &clock_plan);
  if (result.code != OS_OK)
    {
      return result;
    }

  result = os_typed_config_snapshot_clock_outputs_get(snapshot, clock_plan,
      &clock_outputs, &output_count);
  if (result.code != OS_OK)
    {
      return result;
    }

  if (output_count != 1 ||
      clock_plan->resource_id != DT_ICS_H723_UART_CLOCK_RESOURCE_ID ||
      clock_plan->enabled != 1 ||
      clock_plan->source_output_id != DT_ICS_H723_CPU_CLOCK_OUTPUT_ID ||
      clock_outputs[0].output_id != DT_ICS_H723_UART_CLOCK_OUTPUT_ID ||
      clock_outputs[0].clock_id != DT_ICS_H723_UART_CLOCK_RESOURCE_ID ||
      clock_outputs[0].desired_hz != DT_ICS_H723_USART1_KERNEL_HZ ||
      clock_outputs[0].enabled != 1)
    {
      return RESULT(OS_CONFIG_CONFLICT);
    }

  result = os_platform_snapshot_get_pin_state(snapshot,
      DT_ICS_H723_UART_PIN_RESOURCE_ID, &pin_active);
  if (result.code != OS_OK || !pin_goal_matches(pin_active))
    {
      return RESULT(OS_CONFIG_CONFLICT);
    }

  result = os_platform_snapshot_get_irq(snapshot,
      DT_ICS_H723_UART_IRQ_RESOURCE_ID, &irq);
  if (result.code != OS_OK || irq->resource_id !=
        DT_ICS_H723_UART_IRQ_RESOURCE_ID ||
      irq->interrupt_id != DT_ICS_H723_UART_IRQ_NUMBER ||
      irq->trigger != OS_IRQ_LEVEL_HIGH ||
      irq->priority != DT_ICS_H723_UART_IRQ_PRIORITY ||
      irq->cpu_index != 0 || irq->shared != 0)
    {
      return RESULT(OS_CONFIG_CONFLICT);
    }

  HAL_NVIC_DisableIRQ(DT_ICS_H723_UART_IRQN);
  if (irq_attach(DT_ICS_H723_UART_IRQ_NUMBER, uart_irq_dispatch, NULL) < 0)
    {
      return RESULT(OS_IO_ERROR);
    }

  HAL_NVIC_SetPriority(DT_ICS_H723_UART_IRQN,
      DT_ICS_H723_UART_IRQ_LEVEL, 0);
  if ((NVIC_GetPriority(DT_ICS_H723_UART_IRQN) << (8u - __NVIC_PRIO_BITS)) !=
        DT_ICS_H723_UART_IRQ_PRIORITY)
    {
      irq_detach(DT_ICS_H723_UART_IRQ_NUMBER);
      return RESULT(OS_IO_ERROR);
    }

  g_irq_attached = true;
  result = os_clock_provider_register(clock_plan, clock_outputs,
      output_count, &g_clock_ops, &g_clock_registered, &registered);
  if (result.code != OS_OK)
    {
      return result;
    }

  g_clock_registered = true;
  result = os_pin_provider_register(pin_active, NULL, &g_pin_ops,
      &g_pin_registered, &registered);
  if (result.code != OS_OK)
    {
      return RESULT(OS_PARTIAL_FAILURE);
    }

  g_pin_registered = true;
  result = os_irq_provider_register(irq, &g_irq_ops,
      &g_irq_registered, &registered);
  if (result.code != OS_OK)
    {
      return RESULT(OS_PARTIAL_FAILURE);
    }

  g_irq_registered = true;
  return stm32h7_uart_typed_dma_register_routes(snapshot);
}

os_result ics_h723_uart_backend_register(
    os_descriptor_id descriptor, const os_platform_snapshot *snapshot)
{
  if (descriptor == 0 || snapshot == NULL || !g_clock_registered ||
      !g_pin_registered || !g_irq_registered || !g_irq_attached)
    {
      return RESULT(OS_CONFIG_CONFLICT);
    }

  return stm32h7_uart_typed_backend_register(descriptor, snapshot);
}
