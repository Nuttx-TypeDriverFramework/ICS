/* Execute the fatal reset from internal Flash on a dedicated AXI SRAM stack. */
#include <nuttx/typed/memory.h>
#include <nuttx/typed/types.h>
#include <stdint.h>

#define H723_FATAL_STACK_BYTES 2048
#define H723_STRINGIFY_INNER(value) #value
#define H723_STRINGIFY(value) H723_STRINGIFY_INNER(value)

static uint8_t g_h723_fatal_stack[H723_FATAL_STACK_BYTES]
  __attribute__((aligned(8), used, section(".bss.typed_emergency")));

void bsp_typed_fatal_memory_loss(os_backing_id backing_id, os_epoch epoch,
                                 uint32_t reason)
  __attribute__((naked, noreturn, used, section(".text.typed_fatal")));

void bsp_typed_fatal_memory_loss(os_backing_id backing_id, os_epoch epoch,
                                 uint32_t reason)
{
  /* No C code, local object or borrowed external pointer before the stack
   * switch.  The arguments are deliberately not dereferenced: after an
   * irreversible memory loss even the caller's frame can be invalid. */
  __asm volatile (
    "cpsid i\n"
    "ldr r3, =g_h723_fatal_stack + "
       H723_STRINGIFY(H723_FATAL_STACK_BYTES) "\n"
    "msr msp, r3\n"
    "mrs r3, control\n"
    "bic r3, r3, #2\n"
    "msr control, r3\n"
    "isb\n"
    "b up_systemreset\n");
}
