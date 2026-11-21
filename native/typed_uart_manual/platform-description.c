/* Sole selected H723 USART1 platform input for LoadStatic. */
#include <arch/board/board.h>
#include "stm32h723xx.h"
#include <nuttx/typed/memory.h>
#include <nuttx/typed/platform.h>
#include <nuttx/typed/platform_provider.h>
#include <nuttx/typed/resource.h>
#include <nuttx/typed/uart.h>
#include <generated/typed/product_profile.h>
#include "manual_platform.h"

#include <stddef.h>
#include <stdint.h>

#define CPU_CLOCK_DEVICE_ID DT_ICS_H723_CPU_CLOCK_PROVIDER_DEVICE_ID
#define CPU_POWER_DEVICE_ID DT_ICS_H723_CPU_POWER_PROVIDER_DEVICE_ID
#define CPU_MASTER_ID DT_ICS_H723_CPU_MASTER_ID
#define S_CPU_CLOCK DT_ICS_H723_CPU_CLOCK_PROVIDER_PATH
#define S_CPU_POWER DT_ICS_H723_CPU_POWER_PROVIDER_PATH
#define S_UART_PROVIDER DT_ICS_H723_UART_PROVIDER_PATH
#define S_UART DT_ICS_H723_UART_PATH
#define S_CPU_COMPAT DT_ICS_H723_CPU_COMPATIBLE
#define S_UART_COMPAT DT_ICS_H723_UART_COMPATIBLE
#define O_CPU_CLOCK 0u
#define O_CPU_POWER (O_CPU_CLOCK + sizeof(S_CPU_CLOCK))
#define O_UART_PROVIDER (O_CPU_POWER + sizeof(S_CPU_POWER))
#define O_UART (O_UART_PROVIDER + sizeof(S_UART_PROVIDER))
#define O_CPU_COMPAT (O_UART + sizeof(S_UART))
#define O_UART_COMPAT (O_CPU_COMPAT + sizeof(S_CPU_COMPAT))
#define STRING_BYTES (O_UART_COMPAT + sizeof(S_UART_COMPAT))
#define OFF(field) ((uint32_t)offsetof(struct os_generated_platform_image, field))
#define STR(offset, literal) { OFF(strings) + (offset), sizeof(literal) - 1u }
#define OPT(field) OFF(options.field)

struct uart_pin_bytes
{
  os_pin_state_pair_options root;
  os_pin_setting settings[2];
};

struct uart_dma_bytes
{
  os_dma_route_options root;
  uint32_t channel_ids[1];
};

struct uart_transport_bytes
{
  os_transport_policy_options root;
  os_transport_policy_entry entries[2];
};

struct uart_option_bytes
{
  os_power_domain_descriptor cpu_power;
  struct uart_pin_bytes pin;
  os_irq_descriptor irq;
  struct uart_dma_bytes rx_dma;
  struct uart_dma_bytes tx_dma;
  struct uart_transport_bytes transport;
  os_uart_default_options uart;
};

struct os_generated_platform_image
{
  os_platform_description description;
  char strings[STRING_BYTES];
  os_platform_cpu cpus[1];
  os_platform_device devices[4];
  os_clock_switch_plan clocks[2];
  os_clock_output_desc clock_outputs[2];
  os_platform_resource resources[7];
  os_platform_resource_ref resource_refs[6];
  os_platform_dependency dependencies[4];
  os_platform_default defaults[2];
  struct uart_option_bytes options;
  os_platform_boot_action boot_actions[6];
};

_Static_assert(sizeof(os_uart_default_options) == 104u,
               "selected UART option ABI size");
_Static_assert(_Alignof(os_uart_default_options) == 4u,
               "selected UART option ABI alignment");
_Static_assert(offsetof(struct uart_transport_bytes, entries) ==
               sizeof(os_transport_policy_options),
               "transport entries follow root");
_Static_assert(offsetof(struct uart_dma_bytes, channel_ids) % 4u == 0u,
               "DMA channel IDs are aligned");
_Static_assert(sizeof(struct os_generated_platform_image) <
               OS_CFG_PLATFORM_SNAPSHOT_BYTES,
               "selected snapshot arena needs graph and derived views");

const struct os_generated_platform_image os_generated_platform_image =
{
  .description =
  {
    .abi = { sizeof(os_platform_description), 1u, 0u },
    .schema_id = 1u,
    .total_size = sizeof(struct os_generated_platform_image),
    .product_id = DT_ICS_H723_PRODUCT_ID,
    .revision = DT_ICS_H723_PRODUCT_REVISION,
    .strings = { OFF(strings), STRING_BYTES },
    .cpus = { OFF(cpus), 1u },
    .devices = { OFF(devices), 4u },
    .clocks = { OFF(clocks), 2u },
    .clock_outputs = { OFF(clock_outputs), 2u },
    .resources = { OFF(resources), 7u },
    .resource_refs = { OFF(resource_refs), 6u },
    .dependencies = { OFF(dependencies), 4u },
    .defaults = { OFF(defaults), 2u },
    .option_bytes = { OFF(options), sizeof(struct uart_option_bytes) },
    .boot_actions = { OFF(boot_actions), 6u }
  },
  .strings = S_CPU_CLOCK "\0" S_CPU_POWER "\0" S_UART_PROVIDER "\0"
             S_UART "\0" S_CPU_COMPAT "\0" S_UART_COMPAT,
  .cpus =
  {
    {
      .id = 1u, .cpu_index = 0u, .master_id = CPU_MASTER_ID,
      .root_clock_id = DT_ICS_H723_CPU_CLOCK_RESOURCE_ID,
      .power_id = DT_ICS_H723_CPU_POWER_RESOURCE_ID,
      .enabled = 1u,
      .compatible = STR(O_CPU_COMPAT, S_CPU_COMPAT)
    }
  },
  .devices =
  {
    {
      .device_id = CPU_CLOCK_DEVICE_ID,
      .path = STR(O_CPU_CLOCK, S_CPU_CLOCK),
      .enabled = 1u,
      .descriptor_id = DT_ICS_H723_CPU_CLOCK_PROVIDER_DESCRIPTOR_ID
    },
    {
      .device_id = CPU_POWER_DEVICE_ID,
      .path = STR(O_CPU_POWER, S_CPU_POWER),
      .enabled = 1u,
      .descriptor_id = DT_ICS_H723_CPU_POWER_PROVIDER_DESCRIPTOR_ID
    },
    {
      .device_id = DT_ICS_H723_UART_PROVIDER_DEVICE_ID,
      .path = STR(O_UART_PROVIDER, S_UART_PROVIDER),
      .enabled = 1u,
      .descriptor_id = DT_ICS_H723_UART_PROVIDER_DESCRIPTOR_ID
    },
    {
      .device_id = DT_ICS_H723_UART_DEVICE_ID,
      .path = STR(O_UART, S_UART),
      .compatible = STR(O_UART_COMPAT, S_UART_COMPAT),
      .family_id = OS_FAMILY_UART,
      .binding_id = ICS_H723_UART_BINDING_ID,
      .binding_major = 1u,
      .enabled = 1u,
      .descriptor_id = DT_ICS_H723_UART_DESCRIPTOR_ID,
      .resource_first = 0u,
      .resource_count = 6u,
      .default_first = 0u,
      .default_count = 2u
    }
  },
  .clocks =
  {
    {
      .abi = { sizeof(os_clock_switch_plan), 1u, 0u },
      .resource_id = DT_ICS_H723_CPU_CLOCK_RESOURCE_ID,
      .power_id = DT_ICS_H723_CPU_POWER_RESOURCE_ID,
      .enabled = 1u, .ready_timeout_ns = UINT64_C(1000000),
      .output_first = 0u, .output_count = 1u
    },
    {
      .abi = { sizeof(os_clock_switch_plan), 1u, 0u },
      .resource_id = DT_ICS_H723_UART_CLOCK_RESOURCE_ID,
      .source_output_id = DT_ICS_H723_CPU_CLOCK_OUTPUT_ID,
      .power_id = DT_ICS_H723_CPU_POWER_RESOURCE_ID,
      .enabled = 1u, .ready_timeout_ns = UINT64_C(1000000),
      .output_first = 1u, .output_count = 1u
    }
  },
  .clock_outputs =
  {
    {
      .abi = { sizeof(os_clock_output_desc), 1u, 0u },
      .output_id = DT_ICS_H723_CPU_CLOCK_OUTPUT_ID,
      .clock_id = DT_ICS_H723_CPU_CLOCK_RESOURCE_ID,
      .desired_hz = DT_ICS_H723_CPU_HZ,
      .enabled = 1u
    },
    {
      .abi = { sizeof(os_clock_output_desc), 1u, 0u },
      .output_id = DT_ICS_H723_UART_CLOCK_OUTPUT_ID,
      .clock_id = DT_ICS_H723_UART_CLOCK_RESOURCE_ID,
      .desired_hz = DT_ICS_H723_USART1_KERNEL_HZ,
      .enabled = 1u
    }
  },
  .resources =
  {
    {
      .id = DT_ICS_H723_CPU_CLOCK_RESOURCE_ID, .kind = OS_RESOURCE_CLOCK,
      .provider_device_id = CPU_CLOCK_DEVICE_ID
    },
    {
      .id = DT_ICS_H723_CPU_POWER_RESOURCE_ID, .kind = OS_RESOURCE_POWER,
      .provider_device_id = CPU_POWER_DEVICE_ID,
      .option_binding_id = OS_BINDING_POWER_DOMAIN,
      .option_major = 1u,
      .option_offset = OPT(cpu_power),
      .option_size = sizeof(os_power_domain_descriptor)
    },
    {
      .id = DT_ICS_H723_UART_CLOCK_RESOURCE_ID, .kind = OS_RESOURCE_CLOCK,
      .provider_device_id = DT_ICS_H723_UART_PROVIDER_DEVICE_ID
    },
    {
      .id = DT_ICS_H723_UART_PIN_RESOURCE_ID, .kind = OS_RESOURCE_PIN_STATE,
      .provider_device_id = DT_ICS_H723_UART_PROVIDER_DEVICE_ID,
      .option_binding_id = OS_BINDING_PIN_STATE,
      .option_major = 1u,
      .option_offset = OPT(pin),
      .option_size = sizeof(struct uart_pin_bytes)
    },
    {
      .id = DT_ICS_H723_UART_IRQ_RESOURCE_ID, .kind = OS_RESOURCE_IRQ,
      .provider_device_id = DT_ICS_H723_UART_PROVIDER_DEVICE_ID,
      .option_binding_id = OS_BINDING_IRQ,
      .option_major = 1u,
      .option_offset = OPT(irq),
      .option_size = sizeof(os_irq_descriptor)
    },
    {
      .id = DT_ICS_H723_UART_RX_DMA_RESOURCE_ID,
      .kind = OS_RESOURCE_DMA_ROUTE,
      .provider_device_id = DT_ICS_H723_UART_PROVIDER_DEVICE_ID,
      .option_binding_id = OS_BINDING_DMA_ROUTE,
      .option_major = 1u,
      .option_offset = OPT(rx_dma),
      .option_size = sizeof(struct uart_dma_bytes)
    },
    {
      .id = DT_ICS_H723_UART_TX_DMA_RESOURCE_ID,
      .kind = OS_RESOURCE_DMA_ROUTE,
      .provider_device_id = DT_ICS_H723_UART_PROVIDER_DEVICE_ID,
      .option_binding_id = OS_BINDING_DMA_ROUTE,
      .option_major = 1u,
      .option_offset = OPT(tx_dma),
      .option_size = sizeof(struct uart_dma_bytes)
    }
  },
  .resource_refs =
  {
    { DT_ICS_H723_UART_DEVICE_ID, OS_RESOURCE_CLOCK,
      DT_ICS_H723_UART_CLOCK_RESOURCE_ID, 1u, 0u },
    { DT_ICS_H723_UART_DEVICE_ID, OS_RESOURCE_PIN_STATE,
      DT_ICS_H723_UART_PIN_RESOURCE_ID, 3u, 0u },
    { DT_ICS_H723_UART_DEVICE_ID, OS_RESOURCE_IRQ,
      DT_ICS_H723_UART_IRQ_RESOURCE_ID, 4u, 0u },
    { DT_ICS_H723_UART_DEVICE_ID, OS_RESOURCE_POWER,
      DT_ICS_H723_CPU_POWER_RESOURCE_ID, 5u, 0u },
    { DT_ICS_H723_UART_DEVICE_ID, OS_RESOURCE_DMA_ROUTE,
      DT_ICS_H723_UART_RX_DMA_RESOURCE_ID, 6u, 0u },
    { DT_ICS_H723_UART_DEVICE_ID, OS_RESOURCE_DMA_ROUTE,
      DT_ICS_H723_UART_TX_DMA_RESOURCE_ID, 7u, 0u }
  },
  .dependencies =
  {
    { OS_RESOURCE_CLOCK, DT_ICS_H723_CPU_CLOCK_RESOURCE_ID, 0,
      OS_RESOURCE_POWER, DT_ICS_H723_CPU_POWER_RESOURCE_ID, 0,
      OS_BOOT_STAGE_CORE_CLOCKS, 0 },
    { OS_RESOURCE_CLOCK, DT_ICS_H723_UART_CLOCK_RESOURCE_ID, 0,
      OS_RESOURCE_CLOCK, DT_ICS_H723_CPU_CLOCK_RESOURCE_ID, 0,
      OS_BOOT_STAGE_CORE_CLOCKS, 0 },
    { OS_RESOURCE_PIN_STATE, DT_ICS_H723_UART_PIN_RESOURCE_ID, 0,
      OS_RESOURCE_POWER, DT_ICS_H723_CPU_POWER_RESOURCE_ID, 0,
      OS_BOOT_STAGE_DEVICES, 0 },
    { OS_RESOURCE_IRQ, DT_ICS_H723_UART_IRQ_RESOURCE_ID, 0,
      OS_RESOURCE_PIN_STATE, DT_ICS_H723_UART_PIN_RESOURCE_ID, 0,
      OS_BOOT_STAGE_DEVICES, 0 }
  },
  .defaults =
  {
    { DT_ICS_H723_UART_DEVICE_ID, OS_DEVICE_ROLE_PRIMARY,
      OS_BINDING_SUBBINDING_BASE +
      OS_FAMILY_UART * OS_BINDING_FAMILY_STRIDE +
      OS_BINDING_TRANSPORT_POLICY_LOCAL_ID,
      1u, 0u, OPT(transport), sizeof(struct uart_transport_bytes), 0u },
    { DT_ICS_H723_UART_DEVICE_ID, OS_DEVICE_ROLE_PRIMARY,
      ICS_H723_UART_BINDING_ID,
      1u, 0u, OPT(uart), sizeof(os_uart_default_options), 0u }
  },
  .options =
  {
    .cpu_power =
    {
      .abi = { sizeof(os_power_domain_descriptor), 1u, 0u },
      .resource_id = DT_ICS_H723_CPU_POWER_RESOURCE_ID,
      .initial_state = OS_POWER_ON,
      .ready_timeout_ns = UINT64_C(1000000)
    },
    .pin =
    {
      .root =
      {
        .abi = { sizeof(os_pin_state_pair_options), 1u, 0u },
        .active =
        {
          .abi = { sizeof(os_pin_state_options), 1u, 0u },
          .resource_id = DT_ICS_H723_UART_PIN_RESOURCE_ID,
          .state = OS_PIN_STATE_ACTIVE,
          .settings_offset = offsetof(struct uart_pin_bytes, settings),
          .settings_count = 2u
        }
      },
      .settings =
      {
        { DT_ICS_H723_UART_TX_PIN_ID, DT_ICS_H723_UART_PIN_FUNCTION_ID,
          DT_ICS_H723_UART_PIN_PULL, DT_ICS_H723_UART_PIN_DRIVE,
          DT_ICS_H723_UART_PIN_SLEW_ID, 0u, 0u, 0u },
        { DT_ICS_H723_UART_RX_PIN_ID, DT_ICS_H723_UART_PIN_FUNCTION_ID,
          DT_ICS_H723_UART_PIN_PULL, DT_ICS_H723_UART_PIN_DRIVE,
          DT_ICS_H723_UART_PIN_SLEW_ID, 0u, 0u, 0u }
      }
    },
    .irq =
    {
      .abi = { sizeof(os_irq_descriptor), 1u, 0u },
      .resource_id = DT_ICS_H723_UART_IRQ_RESOURCE_ID,
      .interrupt_id = DT_ICS_H723_UART_IRQ_NUMBER,
      .trigger = OS_IRQ_LEVEL_HIGH,
      .priority = DT_ICS_H723_UART_IRQ_PRIORITY,
      .cpu_index = 0u
    },
    .rx_dma =
    {
      .root =
      {
        .abi = { sizeof(os_dma_route_options), 1u, 0u },
        .path_id = DT_ICS_H723_UART_RX_PATH_ID,
        .channel_group = DT_ICS_H723_UART_RX_DMA_RESOURCE_ID,
        .master_id = DT_ICS_H723_UART_DMA_MASTER_ID,
        .route_id = DT_ICS_H723_UART_RX_ROUTE_ID,
        .direction_mask = OS_TRANSPORT_DIRECTION_RX,
        .width_mask = 1u,
        .burst_bytes = 1u,
        .channel_ids_offset = offsetof(struct uart_dma_bytes, channel_ids),
        .channel_ids_count = 1u,
        .maximum_waiters = 1u
      },
      .channel_ids = { DT_ICS_H723_UART_RX_CHANNEL_ID }
    },
    .tx_dma =
    {
      .root =
      {
        .abi = { sizeof(os_dma_route_options), 1u, 0u },
        .path_id = DT_ICS_H723_UART_TX_PATH_ID,
        .channel_group = DT_ICS_H723_UART_TX_DMA_RESOURCE_ID,
        .master_id = DT_ICS_H723_UART_DMA_MASTER_ID,
        .route_id = DT_ICS_H723_UART_TX_ROUTE_ID,
        .direction_mask = OS_TRANSPORT_DIRECTION_TX,
        .width_mask = 1u,
        .burst_bytes = 1u,
        .channel_ids_offset = offsetof(struct uart_dma_bytes, channel_ids),
        .channel_ids_count = 1u,
        .maximum_waiters = 1u
      },
      .channel_ids = { DT_ICS_H723_UART_TX_CHANNEL_ID }
    },
    .transport =
    {
      .root =
      {
        .abi = { sizeof(os_transport_policy_options), 1u, 0u },
        .entries_offset = offsetof(struct uart_transport_bytes, entries),
        .entries_count = 2u
      },
      .entries =
      {
        { 0u, OS_TRANSPORT_DIRECTION_RX,
          DT_ICS_H723_UART_RX_TRANSPORT_MODE,
          DT_ICS_H723_UART_RX_TRANSPORT_PATH_ID,
          DT_ICS_H723_UART_RX_ALLOW_BOUNCE, 0u },
        { 0u, OS_TRANSPORT_DIRECTION_TX,
          DT_ICS_H723_UART_TX_TRANSPORT_MODE,
          DT_ICS_H723_UART_TX_TRANSPORT_PATH_ID,
          DT_ICS_H723_UART_TX_ALLOW_BOUNCE, 0u }
      }
    },
    .uart =
    {
      .abi = { sizeof(os_uart_default_options), 1u, 0u },
      .open =
      {
        .abi = { sizeof(os_uart_open_options), 1u, 0u },
        .rx_ring_bytes = DT_ICS_H723_UART_RX_RING_BYTES,
        .rx_chunk_bytes = DT_ICS_H723_UART_RX_CHUNK_BYTES,
        .rx_profile =
        {
          .abi = { sizeof(os_uart_rx_profile), 1u, 0u },
          .mode = DT_ICS_H723_UART_RX_MODE,
          .delimiter = DT_ICS_H723_UART_RX_DELIMITER,
          .max_packet_bytes = DT_ICS_H723_UART_RX_MODE ==
              OS_UART_RX_DELIMITED_PACKET ?
              DT_ICS_H723_UART_RX_PACKET_BYTES : 0u,
          .packet_pool_count = DT_ICS_H723_UART_RX_MODE ==
              OS_UART_RX_DELIMITED_PACKET ?
              DT_ICS_H723_UART_RX_PACKET_SLOTS : 0u
        }
      },
      .initial_line =
      {
        .abi = { sizeof(os_uart_config), 1u, 0u },
        .baudrate = DT_ICS_H723_UART_BAUDRATE,
        .data_bits = DT_ICS_H723_UART_DATA_BITS,
        .parity = DT_ICS_H723_UART_PARITY,
        .stop_half_bits = DT_ICS_H723_UART_STOP_HALF_BITS,
        .flow_control = DT_ICS_H723_UART_FLOW,
        .rs485_mode = DT_ICS_H723_UART_RS485
      }
    }
  },
  .boot_actions =
  {
    { OS_BOOT_STAGE_CORE_CLOCKS, OS_BOOT_OPERATION_VERIFY_READY,
      { OS_RESOURCE_CLOCK, DT_ICS_H723_CPU_CLOCK_RESOURCE_ID },
      0u, 0u, UINT64_C(1000000) },
    { OS_BOOT_STAGE_CORE_CLOCKS, OS_BOOT_OPERATION_VERIFY_READY,
      { OS_RESOURCE_CLOCK, DT_ICS_H723_UART_CLOCK_RESOURCE_ID },
      0u, 1u, UINT64_C(1000000) },
    { OS_BOOT_STAGE_DEVICES, OS_BOOT_OPERATION_ACTIVATE_PROVIDER,
      { OS_RESOURCE_PIN_STATE, DT_ICS_H723_UART_PIN_RESOURCE_ID },
      0u, 0u, UINT64_C(1000000) },
    { OS_BOOT_STAGE_DEVICES, OS_BOOT_OPERATION_VERIFY_READY,
      { OS_RESOURCE_PIN_STATE, DT_ICS_H723_UART_PIN_RESOURCE_ID },
      0u, 0u, UINT64_C(1000000) },
    { OS_BOOT_STAGE_DEVICES, OS_BOOT_OPERATION_ACTIVATE_PROVIDER,
      { OS_RESOURCE_IRQ, DT_ICS_H723_UART_IRQ_RESOURCE_ID },
      0u, 0u, UINT64_C(1000000) },
    { OS_BOOT_STAGE_DEVICES, OS_BOOT_OPERATION_VERIFY_READY,
      { OS_RESOURCE_IRQ, DT_ICS_H723_UART_IRQ_RESOURCE_ID },
      0u, 0u, UINT64_C(1000000) }
  }
};

const os_platform_description *const os_generated_platform_description =
    &os_generated_platform_image.description;
