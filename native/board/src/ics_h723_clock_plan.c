#include <arch/chip/stm32h723_clock.h>
#include <generated/typed/ics_h723_uart_selected.h>
#include "stm32h7xx_ll_bus.h"
#include "stm32h7xx_ll_rcc.h"

const struct stm32h723_clock_plan g_stm32h723_clock_plan =
{
  .sysclk_source = DT_ICS_H723_SYSCLK_SOURCE,
  .sysclk_status = DT_ICS_H723_SYSCLK_STATUS,
  .pll1_source = DT_ICS_H723_PLL1_SOURCE,
  .pll1_input_range = DT_ICS_H723_PLL1_INPUT_RANGE,
  .cpu_prescaler = DT_ICS_H723_CPU_PRESCALER,
  .ahb_prescaler = DT_ICS_H723_AHB_PRESCALER,
  .apb1_prescaler = DT_ICS_H723_APB1_PRESCALER,
  .apb2_prescaler = DT_ICS_H723_APB2_PRESCALER,
  .apb3_prescaler = DT_ICS_H723_APB3_PRESCALER,
  .apb4_prescaler = DT_ICS_H723_APB4_PRESCALER,
  .usart1_source = DT_ICS_H723_USART1_CLOCK_SOURCE,
  .axi_sram_workaround = DT_ICS_H723_AXI_SRAM_WORKAROUND,
  .hse_hz = DT_ICS_H723_HSE_HZ,
  .pll1_m = DT_ICS_H723_PLL1_M,
  .pll1_n = DT_ICS_H723_PLL1_N,
  .pll1_p = DT_ICS_H723_PLL1_P,
  .uart_gpio_clock = DT_ICS_H723_UART_GPIO_CLOCK_MASK
};
