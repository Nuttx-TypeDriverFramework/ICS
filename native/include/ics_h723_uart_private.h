#ifndef __ICS_H723_UART_PRIVATE_H
#define __ICS_H723_UART_PRIVATE_H

#include <stdint.h>
#include <stdbool.h>
#include <nuttx/typed/platform.h>
#include <nuttx/typed/types.h>
#include <generated/typed/ics_h723_uart_selected.h>
#include <arch/chip/chip.h>
#include <arch/armv7-m/irq_number.h>

/* The selected Boot owner passes its candidate snapshot and descriptor.
 * Resource/IRQ registration is Board-local; hardware transfer state remains
 * in the SoC private adapter. */
os_result ics_h723_uart_register_providers(
    const os_platform_snapshot *snapshot);
os_result ics_h723_uart_backend_register(
    os_descriptor_id descriptor, const os_platform_snapshot *snapshot);

/* Shared pin setup and RCC/GPIO readback for the two USART1 owners. */
void ics_h723_uart_configure_pins(uint32_t pins);
os_result ics_h723_uart_clock_observe(uint64_t *actual_hz);
bool ics_h723_uart_pins_observed(void);

#endif
