/* STM32H723ZG ICS app: 1 MiB flash with 4 KiB boot offset, 320 KiB AXI SRAM, 16 KiB SRAM4. */
/* Values come from the original ICS app linker and the STM32H723 chip.h, not Nucleo sizes. */
MEMORY
{
  flash (rx)  : ORIGIN = 0x08001000, LENGTH = 1020K
  sram  (rwx) : ORIGIN = 0x24000000, LENGTH = 320K
  sram4 (rwx) : ORIGIN = 0x38000000, LENGTH = 16K
}

__ics_flash_start = ORIGIN(flash);
__ics_flash_end = ORIGIN(flash) + LENGTH(flash);
__ics_internal_ram_start = ORIGIN(sram);
__ics_internal_ram_end = ORIGIN(sram) + LENGTH(sram);
/* Flat NuttX up_allocate_heap uses this symbol for the live AXI heap end. */
__ram_end = __ics_internal_ram_end;
__ics_sram4_start = ORIGIN(sram4);
__ics_sram4_end = ORIGIN(sram4) + LENGTH(sram4);

OUTPUT_ARCH(arm)
EXTERN(_vectors)
EXTERN(bsp_typed_fatal_memory_loss)
ENTRY(_stext)
SECTIONS
{
    .text :
    {
        _stext = ABSOLUTE(.);
        *(.vectors)
        KEEP(*(.text.typed_fatal))
        *(.text .text.*)
        *(.fixup)
        *(.gnu.warning)
        *(.rodata .rodata.*)
        *(.gnu.linkonce.t.*)
        *(.glue_7)
        *(.glue_7t)
        *(.got)
        *(.gcc_except_table)
        *(.gnu.linkonce.r.*)
        _etext = ABSOLUTE(.);
    } > flash

    .init_section :
    {
        _sinit = ABSOLUTE(.);
        KEEP(*(SORT_BY_INIT_PRIORITY(.init_array.*) SORT_BY_INIT_PRIORITY(.ctors.*)))
        KEEP(*(.init_array EXCLUDE_FILE(*crtbegin.o *crtbegin?.o *crtend.o *crtend?.o) .ctors))
        _einit = ABSOLUTE(.);
    } > flash

    .ARM.extab :
    {
        *(.ARM.extab*)
    } > flash

    __exidx_start = ABSOLUTE(.);
    .ARM.exidx :
    {
        *(.ARM.exidx*)
    } > flash
    __exidx_end = ABSOLUTE(.);

    .data : ALIGN(4)
    {
        _sdata = ABSOLUTE(.);
        *(.data .data.*)
        *(.gnu.linkonce.d.*)
        CONSTRUCTORS
        . = ALIGN(4);
        _edata = ABSOLUTE(.);
    } > sram AT > flash

    _sidata = LOADADDR(.data);

    .ramfunc : ALIGN(4)
    {
        _sramfuncs = ABSOLUTE(.);
        *(.ramfunc .ramfunc.*)
        . = ALIGN(4);
        _eramfuncs = ABSOLUTE(.);
    } > sram AT > flash
    _framfuncs = LOADADDR(.ramfunc);

    .bss (NOLOAD) : ALIGN(8)
    {
        _sbss = ABSOLUTE(.);
        __ics_typed_emergency_start = ABSOLUTE(.);
        KEEP(*(.bss.typed_emergency))
        __ics_typed_emergency_end = ABSOLUTE(.);
        *(.bss .bss.*)
        *(.gnu.linkonce.b.*)
        *(COMMON)
        . = ALIGN(8);
        _ebss = ABSOLUTE(.);
    } > sram

    /* Emit the D3 power domain section for locating BDMA data
     *
     * Static data with locate_data(".sram4") will be located
     * at start of SRAM4; the rest of SRAM4 will be added to the heap.
     */

    .sram4_reserve (NOLOAD) :
    {
        *(.sram4)
        . = ALIGN(4);
        _sram4_heap_start = ABSOLUTE(.);
    } > sram4

    /* Stabs debugging sections. */

    .stab 0 : { *(.stab) }
    .stabstr 0 : { *(.stabstr) }
    .stab.excl 0 : { *(.stab.excl) }
    .stab.exclstr 0 : { *(.stab.exclstr) }
    .stab.index 0 : { *(.stab.index) }
    .stab.indexstr 0 : { *(.stab.indexstr) }
    .comment 0 : { *(.comment) }
    .debug_abbrev 0 : { *(.debug_abbrev) }
    .debug_info 0 : { *(.debug_info) }
    .debug_line 0 : { *(.debug_line) }
    .debug_pubnames 0 : { *(.debug_pubnames) }
    .debug_aranges 0 : { *(.debug_aranges) }
}

ASSERT(_ebss <= __ics_internal_ram_end,
       "B0/B1 static data exceeds internal AXI SRAM")
ASSERT(__ics_typed_emergency_start >= __ics_internal_ram_start &&
       __ics_typed_emergency_end <= __ics_internal_ram_end &&
       __ics_typed_emergency_end - __ics_typed_emergency_start == 2048,
       "typed emergency stack must occupy 2048 bytes in AXI SRAM")
