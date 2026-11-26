/* Clean Flash + AXI-SRAM linker script for ICS STM32H723ZG */

MEMORY
{
  flash (rx)  : ORIGIN = 0x08000000, LENGTH = 1024K
  sram  (rwx) : ORIGIN = 0x24000000, LENGTH = 320K
}

OUTPUT_ARCH(arm)
EXTERN(_vectors)
ENTRY(start)

_eram = ORIGIN(sram) + LENGTH(sram);

SECTIONS
{
  .text :
  {
    _stext = ABSOLUTE(.);
    KEEP(*(.vectors))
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

    . = ALIGN(4);
    __os_driver_reg_start = ABSOLUTE(.);
    KEEP(*(.os_driver_reg))
    __os_driver_reg_end = ABSOLUTE(.);

    . = ALIGN(4);
    __os_init_start = ABSOLUTE(.);
    KEEP(*(SORT_BY_NAME(.os_init.*)))
    __os_init_end = ABSOLUTE(.);

    . = ALIGN(4);
    _etext = ABSOLUTE(.);
  } > flash

  .init_section : ALIGN(4)
  {
    _sinit = ABSOLUTE(.);
    KEEP(*(SORT_BY_INIT_PRIORITY(.init_array.*) SORT_BY_INIT_PRIORITY(.ctors.*)))
    KEEP(*(.init_array EXCLUDE_FILE(*crtbegin.o *crtbegin?.o *crtend.o *crtend?.o) .ctors))
    _einit = ABSOLUTE(.);
  } > flash

  .ARM.extab : ALIGN(4)
  {
    *(.ARM.extab*)
  } > flash

  .ARM.exidx : ALIGN(4)
  {
    __exidx_start = ABSOLUTE(.);
    *(.ARM.exidx*)
    __exidx_end = ABSOLUTE(.);
  } > flash

  _eronly = ABSOLUTE(.);

  .ram_vectors (NOLOAD) :
  {
    . = ALIGN(1024);
    _ram_vectors = ABSOLUTE(.);
    *(.ram_vectors)
  } > sram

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

  .bss (NOLOAD) : ALIGN(32)
  {
    _sbss = ABSOLUTE(.);
    *(.bss.dma_pool)
    *(.bss .bss.*)
    *(.gnu.linkonce.b.*)
    *(COMMON)
    . = ALIGN(8);
    _ebss = ABSOLUTE(.);
  } > sram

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
