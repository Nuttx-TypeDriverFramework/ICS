/* The selected NuttX init task exercises the public typed UART surface. */
#include <nuttx/typed/device.h>
#include <nuttx/typed/device_query.h>
#include <nuttx/typed/request.h>
#include <nuttx/typed/uart.h>
#include <generated/typed/ics_h723_uart_selected.h>

#include <assert.h>
#include <stdbool.h>
#include <stdint.h>
#include <string.h>
#include <syslog.h>
#include <time.h>

static volatile uint32_t g_uart_event_count;

static void uart_event(void *context, const os_uart_event *event)
{
  if (context == &g_uart_event_count && event != NULL)
    {
      __atomic_add_fetch(&g_uart_event_count, 1u, __ATOMIC_RELAXED);
    }
}

static bool deadline_after_ms(uint32_t milliseconds, os_deadline *out)
{
  struct timespec now;
  uint64_t base;
  if (out == NULL || clock_gettime(CLOCK_MONOTONIC, &now) != 0 ||
      now.tv_sec < 0 || now.tv_nsec < 0)
    {
      return false;
    }
  base = (uint64_t)now.tv_sec * UINT64_C(1000000000) +
         (uint64_t)now.tv_nsec;
  if (base > UINT64_MAX - (uint64_t)milliseconds * UINT64_C(1000000))
    {
      return false;
    }
  out->monotonic_ns = base +
      (uint64_t)milliseconds * UINT64_C(1000000);
  return true;
}

static bool send_checked(os_uart_session *uart, const uint8_t *bytes,
                         uint32_t length)
{
  os_uart_progress progress = { 0 };
  os_deadline deadline;
  os_result result;
  if (!deadline_after_ms(2000u, &deadline))
    {
      return false;
    }
  progress.completion.abi.abi_size = sizeof(progress);
  progress.completion.abi.abi_major = 1u;
  result = os_uart_send(uart, bytes, length, deadline, &progress);
  return result.code == OS_OK &&
         progress.completion.result.code == OS_OK &&
         progress.progress_valid != 0 &&
         progress.bytes_on_wire == length && progress.line_complete != 0;
}

int ics_app_main(int argc, char *argv[])
{
  uint8_t banner[] = "ICS H723 typed UART ready\r\n";
  os_device_open_options open_options = { 0 };
  os_unknown *unknown = NULL;
  os_interface_ref *interface_ref = NULL;
  os_uart_session *uart = NULL;
  os_subscription *subscription = NULL;
  os_uart_rx_lease *lease = NULL;
  os_uart_rx_view view = { 0 };
  os_deadline deadline;
  os_result result;
  static uint8_t echo[DT_ICS_H723_UART_RX_CHUNK_BYTES];
  uint32_t i;
  int status = 1;
  (void)argc;
  (void)argv;

  if (!deadline_after_ms(2000u, &deadline))
    {
      goto done;
    }
  open_options.abi.abi_size = sizeof(open_options);
  open_options.abi.abi_major = 1u;
  open_options.deadline = deadline;
  result = os_device_open(DT_ICS_H723_UART_PATH, &open_options, &unknown);
  if (result.code != OS_OK)
    {
      syslog(LOG_ERR, "typed UART Open: %lu\n", (unsigned long)result.code);
      goto done;
    }
  result = os_unknown_query_interface(unknown, &OS_INTERFACE_UART,
                                      1u, 0u, &interface_ref);
  if (result.code != OS_OK)
    {
      goto done;
    }
  result = os_interface_ref_release(interface_ref);
  if (result.code != OS_OK)
    {
      goto done;
    }
  interface_ref = NULL;
  result = os_unknown_query_uart(unknown, &uart);
  if (result.code != OS_OK)
    {
      goto done;
    }
  result = os_uart_subscribe(uart,
      (1u << (OS_UART_EVENT_RX_AVAILABLE - 1u)) |
      (1u << (OS_UART_EVENT_RX_ERROR - 1u)) |
      (1u << (OS_UART_EVENT_STATE - 1u)),
      uart_event, (void *)&g_uart_event_count, &subscription);
  if (result.code != OS_OK || !send_checked(uart, banner,
                                             sizeof(banner) - 1u))
    {
      goto done;
    }

  for (i = 0; i < 32u; i++)
    {
      if (!deadline_after_ms(1000u, &deadline))
        {
          goto done;
        }
      result = os_uart_receive(uart, deadline, &lease);
      if (result.code == OS_TIMEOUT)
        {
          status = 0;
          break;
        }
      if (result.code != OS_OK)
        {
          goto done;
        }
      view.abi.abi_size = sizeof(view);
      view.abi.abi_major = 1u;
      result = os_uart_rx_get_view(lease, &view);
      if (result.code != OS_OK || view.length > sizeof(echo) ||
          (view.length != 0u && view.bytes == NULL) ||
          view.delivery_mode != DT_ICS_H723_UART_RX_MODE)
        {
          goto done;
        }
      if (view.length != 0u)
        {
          memcpy(echo, view.bytes, view.length);
        }
      result = os_uart_release_rx(lease);
      if (result.code != OS_OK)
        {
          goto done;
        }
      lease = NULL;
      if (view.length != 0u && !send_checked(uart, echo, view.length))
        {
          goto done;
        }
    }
  if (i == 32u)
    {
      status = 0;
    }

done:
  if (lease != NULL)
    {
      if (os_uart_release_rx(lease).code != OS_OK)
        {
          PANIC();
        }
    }
  if (interface_ref != NULL)
    {
      if (os_interface_ref_release(interface_ref).code != OS_OK)
        {
          PANIC();
        }
    }
  if (uart != NULL && deadline_after_ms(2000u, &deadline))
    {
      (void)os_uart_drain(uart, deadline);
    }
  if (subscription != NULL)
    {
      for (;;)
        {
          if (!deadline_after_ms(2000u, &deadline))
            {
              PANIC();
            }
          result = os_subscription_close(subscription, deadline);
          if (result.code == OS_OK)
            {
              break;
            }
          if (result.code != OS_TIMEOUT && result.code != OS_BUSY)
            {
              PANIC();
            }
        }
      if (os_subscription_release(subscription).code != OS_OK)
        {
          PANIC();
        }
    }
  if (unknown != NULL)
    {
      for (;;)
        {
          if (!deadline_after_ms(2000u, &deadline))
            {
              PANIC();
            }
          result = os_device_close(unknown, deadline);
          if (result.code == OS_OK)
            {
              break;
            }
          if (result.code != OS_TIMEOUT && result.code != OS_BUSY)
            {
              PANIC();
            }
        }
      if ((uart != NULL && os_uart_release(uart).code != OS_OK) ||
          os_unknown_release(unknown).code != OS_OK)
        {
          PANIC();
        }
    }
  return status;
}
