#ifndef __ICS_H723_CPU_PROVIDERS_H
#define __ICS_H723_CPU_PROVIDERS_H

#include <nuttx/typed/platform.h>
#include <nuttx/typed/platform_provider.h>
#include <generated/typed/ics_h723_uart_selected.h>

#define ICS_H723_CPU_POWER_INITIAL_STATE OS_POWER_ON
os_result ics_h723_cpu_clock_provider_register(
    const os_platform_snapshot *snapshot, os_resource_id clock_id,
    os_provider **out);
os_result ics_h723_cpu_power_provider_register(
    const os_platform_snapshot *snapshot, os_resource_id power_id,
    os_provider **out);

#endif
