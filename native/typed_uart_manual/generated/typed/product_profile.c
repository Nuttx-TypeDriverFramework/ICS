#include "product_profile.h"
#include "memory_internal.h"
#include "../../manual_platform.h"

const os_cfg_device_capacity os_cfg_device_capacities[OS_CFG_DEVICES_COUNT] =
{
  { DT_ICS_H723_UART_DEVICE_ID,
    DT_ICS_H723_UART_SESSION_SLOTS,
    DT_ICS_H723_UART_REQUEST_SLOTS,
    DT_ICS_H723_UART_RX_EVENTS,
    DT_ICS_H723_UART_RESULT_BYTES_PER_REQUEST,
    DT_ICS_H723_UART_DESCRIPTOR_BYTES_PER_REQUEST,
    DT_ICS_H723_UART_COPY_TX_BYTES }
};
const os_cfg_uart_capacity os_cfg_uart_capacities[OS_CFG_UARTS_COUNT] =
{
  { DT_ICS_H723_UART_DEVICE_ID,
    DT_ICS_H723_UART_RX_RING_BYTES,
    DT_ICS_H723_UART_RX_CHUNK_SLOTS,
    DT_ICS_H723_UART_RX_CHUNK_BYTES,
    DT_ICS_H723_UART_RX_PACKET_SLOTS,
    DT_ICS_H723_UART_RX_PACKET_BYTES,
    DT_ICS_H723_UART_METADATA_RECEIVERS }
};

_Static_assert(OS_CFG_DEVICES_COUNT == 1u, "one selected device");
_Static_assert(OS_CFG_UARTS_COUNT == 1u, "one selected UART");
_Static_assert(OS_CFG_UART_RX_CHUNK_SLOTS_TOTAL *
               DT_ICS_H723_UART_RX_CHUNK_BYTES ==
               OS_CFG_UART_RX_RING_BYTES_TOTAL, "selected RX slots");
_Static_assert(OS_CFG_UART_RX_ALIGNMENT == 32u &&
               OS_CFG_UART_RX_RING_BYTES_TOTAL %
                   OS_CFG_UART_RX_ALIGNMENT == 0u &&
               DT_ICS_H723_UART_RX_CHUNK_BYTES %
                   OS_CFG_UART_RX_ALIGNMENT == 0u,
               "selected RX chunks own complete H723 cache lines");
_Static_assert(OS_CFG_UART_METADATA_RECEIPTS_TOTAL >=
               DT_ICS_H723_UART_RX_PACKET_SLOTS *
               DT_ICS_H723_UART_METADATA_RECEIVERS,
               "packet pool times metadata receiver capacity");
_Static_assert(OS_CFG_MEMORY_MAPPINGS >=
               OS_CFG_UART_RX_CHUNK_SLOTS_TOTAL + 1u,
               "four RX mappings plus one concurrent TX mapping");
_Static_assert(sizeof(os_cfg_device_capacities) /
               sizeof(os_cfg_device_capacities[0]) == OS_CFG_DEVICES_COUNT,
               "device capacity count");
_Static_assert(sizeof(os_cfg_uart_capacities) /
               sizeof(os_cfg_uart_capacities[0]) == OS_CFG_UARTS_COUNT,
               "UART capacity count");

const os_typed_pool_class_config os_generated_pool_classes[1] =
{
  { 0u, 0u, 0u }
};
const os_typed_pool_block_config os_generated_pool_blocks[1] =
{
  { 0u, UINT64_C(0), 0u, 0u }
};
const os_typed_pool_class_path_span os_generated_pool_class_paths[1] =
{
  { 0u, 0u }
};
const os_transport_path_id os_generated_pool_permitted_path_ids[1] =
{
  0u
};
