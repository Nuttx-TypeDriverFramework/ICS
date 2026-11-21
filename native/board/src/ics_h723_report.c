/* H723ZG internal memory and UART DMA reachability facts. */
#include <nuttx/config.h>
#include <nuttx/mm/mm.h>
#include <nuttx/typed/memory.h>
#include <nuttx/typed/platform.h>
#include <arch/chip/stm32h7_typed_cache.h>
#include <arch/chip/stm32h7_typed_master.h>
#include <arch/chip/stm32h7_typed_silicon.h>
#include <arch/board/board.h>
#include <ics_h723_report_shape.h>
#include <ics_h723_uart_private.h>
#include <arch/chip/stm32h723_memory.h>
#include "stm32h723xx.h"

#include <stdint.h>
#include <stddef.h>
#include <stdbool.h>

#include "mm.h"

#define RESULT(c) ((os_result){(c), OS_DOMAIN_PLATFORM, 0, 0})

#if !defined(CONFIG_ARCH_CHIP_STM32H723ZG) || \
    !defined(CONFIG_STM32_FLASH_CONFIG_G)
#  error "ICS H723ZG report requires the exact selected part and 1 MiB Flash"
#endif

enum
{
  H723_FLASH = 1,
  H723_AXI_SRAM = 3,
  H723_SRAM1 = 4,
  H723_SRAM2 = 5,
  H723_SRAM4 = 6
};

/* TCM enablement belongs to the bootloader; this image does not publish TCM. */
static const os_memory_region_desc g_regions[] =
{
  {H723_FLASH, OS_MEMORY_FLASH, H723_FLASH_BASE,
   STM32H7_TYPED_H723_FLASH_BYTES,
   1, OS_MEMORY_READY, 0, 0},
  {H723_AXI_SRAM, OS_MEMORY_RAM, H723_AXI_SRAM_BASE, H723_AXI_SRAM_SIZE,
   3, OS_MEMORY_READY, 1, 0},
  {H723_SRAM1, OS_MEMORY_RAM, H723_SRAM1_BASE, H723_SRAM1_SIZE,
   4, OS_MEMORY_READY, 0, 0},
  {H723_SRAM2, OS_MEMORY_RAM, H723_SRAM2_BASE, H723_SRAM2_SIZE,
   5, OS_MEMORY_READY, 0, 0},
  {H723_SRAM4, OS_MEMORY_RAM, H723_SRAM4_BASE, H723_SRAM4_SIZE,
   6, OS_MEMORY_READY, 0, 0}
};

static const os_bus_master_desc g_masters[] =
{
  {STM32H7_TYPED_CPU_MASTER_ID, OS_MASTER_CPU, 0, 0, 1, 0},
  {DT_ICS_H723_UART_DMA_MASTER_ID, OS_MASTER_DMA, 1,
   0, 0, 0} /* DMA1 is physical but not a separate selected Device row. */
};

static const os_master_address_view g_views[] =
{
  {1, H723_FLASH, STM32H7_TYPED_CPU_MASTER_ID, 0,
   H723_FLASH_BASE, STM32H7_TYPED_H723_FLASH_BYTES},
  {3, H723_AXI_SRAM, STM32H7_TYPED_CPU_MASTER_ID, 0,
   H723_AXI_SRAM_BASE, H723_AXI_SRAM_SIZE},
  {4, H723_SRAM1, STM32H7_TYPED_CPU_MASTER_ID, 0,
   H723_SRAM1_BASE, H723_SRAM1_SIZE},
  {5, H723_SRAM2, STM32H7_TYPED_CPU_MASTER_ID, 0,
   H723_SRAM2_BASE, H723_SRAM2_SIZE},
  {6, H723_SRAM4, STM32H7_TYPED_CPU_MASTER_ID, 0,
   H723_SRAM4_BASE, H723_SRAM4_SIZE},
  {DT_ICS_H723_UART_DMA_AXI_VIEW_ID, H723_AXI_SRAM,
   DT_ICS_H723_UART_DMA_MASTER_ID, 0, H723_AXI_SRAM_BASE, H723_AXI_SRAM_SIZE}
};

static const os_master_region_edge g_edges[] =
{
  {STM32H7_TYPED_CPU_MASTER_ID, 1, OS_MEM_READ | OS_MEM_EXECUTE, 1},
  {STM32H7_TYPED_CPU_MASTER_ID, 3, OS_MEM_READ | OS_MEM_WRITE, 1},
  {STM32H7_TYPED_CPU_MASTER_ID, 4, OS_MEM_READ | OS_MEM_WRITE, 1},
  {STM32H7_TYPED_CPU_MASTER_ID, 5, OS_MEM_READ | OS_MEM_WRITE, 1},
  {STM32H7_TYPED_CPU_MASTER_ID, 6, OS_MEM_READ | OS_MEM_WRITE, 1},
  {DT_ICS_H723_UART_DMA_MASTER_ID, DT_ICS_H723_UART_DMA_AXI_VIEW_ID,
   OS_MEM_READ | OS_MEM_WRITE, 1}
};

/* DMA1's selected DMAMUX USART1 request lines share the one AXI SRAM view.
 * DTCM and SRAM1/2 are deliberately absent from this DMA reachability
 * report until their independent bus-path facts are proved. */
static const os_transport_path_desc g_uart_paths[] =
{
  {DT_ICS_H723_UART_RX_PATH_ID, DT_ICS_H723_UART_DEVICE_ID,
   DT_ICS_H723_UART_DMA_MASTER_ID, OS_TRANSPORT_DIRECTION_RX,
   1u, 1u, 1u, 65535u, 1u, 0u,
   DT_ICS_H723_UART_RX_ROUTE_ID, DT_ICS_H723_UART_RX_DMA_RESOURCE_ID, 1u, 1u},
  {DT_ICS_H723_UART_TX_PATH_ID, DT_ICS_H723_UART_DEVICE_ID,
   DT_ICS_H723_UART_DMA_MASTER_ID, OS_TRANSPORT_DIRECTION_TX,
   1u, 1u, 1u, 65535u, 1u, 0u,
   DT_ICS_H723_UART_TX_ROUTE_ID, DT_ICS_H723_UART_TX_DMA_RESOURCE_ID, 1u, 1u}
};

static const os_cpu_memory_snapshot g_axi_uncached[] =
{
  {STM32H7_TYPED_CPU_MASTER_ID, 3, 0, H723_AXI_SRAM_SIZE,
   OS_MEM_READ | OS_MEM_WRITE, OS_CACHE_NONE, 0, 0, 1, 0}
};

static const os_cpu_memory_snapshot g_axi_write_through[] =
{
  {STM32H7_TYPED_CPU_MASTER_ID, 3, 0, H723_AXI_SRAM_SIZE,
   OS_MEM_READ | OS_MEM_WRITE, OS_CACHE_WRITE_THROUGH, __SCB_DCACHE_LINE_SIZE, 0, 1,
   STM32H7_TYPED_CACHE_HOOK_ID}
};

static const os_cpu_memory_snapshot g_axi_write_back[] =
{
  {STM32H7_TYPED_CPU_MASTER_ID, 3, 0, H723_AXI_SRAM_SIZE,
   OS_MEM_READ | OS_MEM_WRITE, OS_CACHE_WRITE_BACK, __SCB_DCACHE_LINE_SIZE, 0, 1,
   STM32H7_TYPED_CACHE_HOOK_ID}
};

extern uint8_t __ics_flash_start[];
extern uint8_t __ics_flash_end[];
extern uint8_t __ics_internal_ram_start[];
extern uint8_t __ics_internal_ram_end[];
extern uint8_t _ebss[];

/* These are live OS claims, not a proposed product placement.  The flat
 * first heap is initialized before Core collects its BootOnly report. */
static os_memory_reservation
  g_base_reservations[ICS_H723_BASE_RESERVATION_ROWS];
static bool g_base_reservations_ready;

_Static_assert(ICS_H723_BASE_RESERVATION_ROWS == 4,
               "H723 base claim count must match live linker/heap rows");

static os_result h723_collect_base_reservations(void)
{
  uintptr_t flash_start = (uintptr_t)__ics_flash_start;
  uintptr_t flash_end = (uintptr_t)__ics_flash_end;
  uintptr_t axi_start = (uintptr_t)__ics_internal_ram_start;
  uintptr_t axi_end = (uintptr_t)__ics_internal_ram_end;
  uintptr_t bss_end = (uintptr_t)_ebss;
  uintptr_t stack_end;
  uintptr_t heap_start;
  uintptr_t heap_end;

  if (g_base_reservations_ready)
    {
      return RESULT(OS_OK);
    }

  if (USR_HEAP == NULL || USR_HEAP->mm_nregions != 1 ||
      USR_HEAP->mm_heapstart[0] == NULL ||
      USR_HEAP->mm_heapend[0] == NULL ||
      flash_start < H723_FLASH_BASE || flash_end <= flash_start ||
      flash_end > H723_FLASH_BASE + STM32H7_TYPED_H723_FLASH_BYTES ||
      axi_start != H723_AXI_SRAM_BASE ||
      axi_end != H723_AXI_SRAM_BASE + H723_AXI_SRAM_SIZE ||
      bss_end <= axi_start || bss_end >= axi_end ||
      CONFIG_IDLETHREAD_STACKSIZE >= axi_end - bss_end)
    {
      return RESULT(OS_UNAVAILABLE);
    }

  stack_end = bss_end + CONFIG_IDLETHREAD_STACKSIZE;
  heap_start = (uintptr_t)USR_HEAP->mm_heapstart[0];
  heap_end = (uintptr_t)USR_HEAP->mm_heapend[0] +
             MM_SIZEOF_ALLOCNODE;
  if (heap_start < stack_end || heap_start - stack_end >= MM_ALIGN ||
      heap_end <= heap_start || heap_end > axi_end)
    {
      return RESULT(OS_UNAVAILABLE);
    }

  g_base_reservations[0] = (os_memory_reservation)
    {1, H723_FLASH, flash_start - H723_FLASH_BASE,
     flash_end - flash_start, OS_RES_CODE, 0};
  g_base_reservations[1] = (os_memory_reservation)
    {2, H723_AXI_SRAM, 0, bss_end - axi_start, OS_RES_FIRMWARE, 0};
  g_base_reservations[2] = (os_memory_reservation)
    {3, H723_AXI_SRAM, bss_end - axi_start,
     heap_start - bss_end, OS_RES_STACK, 0};
  g_base_reservations[3] = (os_memory_reservation)
    {4, H723_AXI_SRAM, heap_start - axi_start,
     heap_end - heap_start, OS_RES_HEAP, 0};
  g_base_reservations_ready = true;
  return RESULT(OS_OK);
}

_Static_assert(sizeof(g_regions) / sizeof(g_regions[0]) ==
               ICS_H723_BOOT_REGION_ROWS &&
               sizeof(g_masters) / sizeof(g_masters[0]) ==
               ICS_H723_BOOT_MASTER_ROWS &&
               sizeof(g_views) / sizeof(g_views[0]) ==
               ICS_H723_BOOT_VIEW_ROWS &&
               sizeof(g_edges) / sizeof(g_edges[0]) ==
               ICS_H723_BOOT_EDGE_ROWS &&
               sizeof(g_axi_uncached) / sizeof(g_axi_uncached[0]) ==
               ICS_H723_BOOT_CPU_ROWS &&
               sizeof(g_uart_paths) / sizeof(g_uart_paths[0]) ==
               ICS_H723_BOOT_DMA_PATH_ROWS,
               "H723 report envelope and actual static tables disagree");

os_result bsp_collect_platform_report(uint32_t boot_stage,
                                      os_platform_report_view *out)
{
  os_result result;
  uint32_t platform_id;
  uint16_t revision_id;
  uint32_t cache_mode;
  uint32_t line_bytes;
  uint32_t hook_id;
  const os_cpu_memory_snapshot *cpu_state;

  if (out == NULL)
    {
      return RESULT(OS_INVALID_ARGUMENT);
    }

  if (boot_stage != OS_BOOT_STAGE_SAFE_INTERNAL &&
      boot_stage != OS_BOOT_STAGE_CORE_CLOCKS &&
      boot_stage != OS_BOOT_STAGE_EXTERNAL_MEMORY)
    {
      return RESULT(OS_UNAVAILABLE);
    }

  result = stm32h7_typed_silicon_identify(&platform_id, &revision_id);
  if (result.code != OS_OK)
    {
      return result;
    }

  if (!stm32h7_cache_hooks_registered())
    {
      result = stm32h7_register_cache_hooks();
      if (result.code != OS_OK)
        {
          return result;
        }
    }

  result = h723_collect_base_reservations();
  if (result.code != OS_OK)
    {
      return result;
    }

  result = stm32h7_typed_cache_policy(H723_AXI_SRAM_BASE, H723_AXI_SRAM_SIZE,
                                      &cache_mode, &line_bytes, &hook_id);
  if (result.code != OS_OK)
    {
      return result;
    }

  if (cache_mode == OS_CACHE_NONE && line_bytes == 0 && hook_id == 0)
    {
      cpu_state = g_axi_uncached;
    }
  else if (line_bytes == __SCB_DCACHE_LINE_SIZE && hook_id == STM32H7_TYPED_CACHE_HOOK_ID &&
           cache_mode == OS_CACHE_WRITE_THROUGH)
    {
      cpu_state = g_axi_write_through;
    }
  else if (line_bytes == __SCB_DCACHE_LINE_SIZE && hook_id == STM32H7_TYPED_CACHE_HOOK_ID &&
           cache_mode == OS_CACHE_WRITE_BACK)
    {
      cpu_state = g_axi_write_back;
    }
  else
    {
      return RESULT(OS_UNAVAILABLE);
    }

  out->abi.abi_size = sizeof(*out);
  out->abi.abi_major = 1;
  out->abi.abi_minor = 0;
  out->schema_major = 1;
  out->schema_minor = 0;
  out->platform_id = platform_id;
  out->boot_stage = boot_stage;
  out->regions = g_regions;
  out->region_count = sizeof(g_regions) / sizeof(g_regions[0]);
  out->masters = g_masters;
  out->master_count = sizeof(g_masters) / sizeof(g_masters[0]);
  out->views = g_views;
  out->view_count = sizeof(g_views) / sizeof(g_views[0]);
  out->edges = g_edges;
  out->edge_count = sizeof(g_edges) / sizeof(g_edges[0]);
  out->cpu_state = cpu_state;
  out->cpu_state_count = ICS_H723_BOOT_CPU_ROWS;
  out->reservations = g_base_reservations;
  out->reservation_count = ICS_H723_BASE_RESERVATION_ROWS;
  out->paths = g_uart_paths;
  out->path_count = ICS_H723_BOOT_DMA_PATH_ROWS;
  (void)revision_id; /* Readable group stepping, not an exact board ID. */
  return RESULT(OS_OK);
}
