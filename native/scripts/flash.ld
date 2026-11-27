/* Multi-domain Flash + AXI-SRAM + DTCM + D2/D3 Non-Cacheable DMA linker script for ICS STM32H723ZG */

MEMORY
{
  flash  (rx)  : ORIGIN = 0x08000000, LENGTH = 1024K
  dtcm   (rw)  : ORIGIN = 0x20000000, LENGTH = 128K
  sram   (rwx) : ORIGIN = 0x24000000, LENGTH = 320K
  d2sram (rw)  : ORIGIN = 0x30000000, LENGTH = 32K
  d3sram (rw)  : ORIGIN = 0x38000000, LENGTH = 16K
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

  /* Domain-partitioned Non-Cacheable DMA pools (MPU TEX=001, C=0, B=0) placed
   * strictly BEFORE .bss so wildcard *(.bss.*) never captures DMA pools into
   * Write-Back AXI SRAM.
   */
  .dma_nc_d2 (NOLOAD) : ALIGN(32)
  {
    _sdma_nc_d2 = ABSOLUTE(.);
    *(.bss.dma_nc_d2*)
    *(.bss.dma_nc_axi*)
    . = ALIGN(32);
    _edma_nc_d2 = ABSOLUTE(.);
  } > d2sram

  .dma_nc_d3 (NOLOAD) : ALIGN(32)
  {
    _sdma_nc_d3 = ABSOLUTE(.);
    *(.bss.dma_nc_d3*)
    . = ALIGN(32);
    _edma_nc_d3 = ABSOLUTE(.);
  } > d3sram

  .dtcm_bss (NOLOAD) : ALIGN(32)
  {
    _sdtcm_bss = ABSOLUTE(.);
    *(.dtcm_bss .dtcm_bss.*)
    . = ALIGN(32);
    _edtcm_bss = ABSOLUTE(.);
  } > dtcm

  .bss (NOLOAD) : ALIGN(32)
  {
    _sbss = ABSOLUTE(.);
    *(.bss .bss.*)
    *(.gnu.linkonce.b.*)
    *(COMMON)
    . = ALIGN(32);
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

INCLUDE "firmware_layout.ld"
