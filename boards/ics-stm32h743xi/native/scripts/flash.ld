/* Multi-domain Flash + AXI-SRAM + DTCM All-Cacheable linker script for ICS STM32H743XIH6 Core Board V1.1
 *
 * STM32H743XIH6 (TFBGA240+25, Rev V, 480 MHz):
 *   - Internal Flash : 2048 KB @ 0x08000000 (Dual-Bank, 128 KB sectors)
 *   - DTCM           :  128 KB @ 0x20000000
 *   - AXI SRAM (D1)  :  512 KB @ 0x24000000
 *   - D2 SRAM1/2/3   :  288 KB @ 0x30000000 (auto-patched by patch_onchip_heaps.py)
 *   - D3 SRAM4       :   64 KB @ 0x38000000 (auto-patched by patch_onchip_heaps.py)
 *   - External SDRAM :   32 MB @ 0xD0000000 (FMC Bank 2, 32-bit IS42S32800J-7BLI, Path-B runtime heap / LTDC FB)
 */

MEMORY
{
  flash  (rx)  : ORIGIN = 0x08000000, LENGTH = 2048K
  dtcm   (rw)  : ORIGIN = 0x20000000, LENGTH = 128K
  sram   (rwx) : ORIGIN = 0x24000000, LENGTH = 512K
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

  .dtcm_bss (NOLOAD) : ALIGN(32)
  {
    _sdtcm_bss = ABSOLUTE(.);
    *(.dtcm_bss .dtcm_bss.*)
    . = ALIGN(32);
    _edtcm_bss = ABSOLUTE(.);
  } > dtcm

  .bss (NOLOAD) : ALIGN(64)
  {
    _sbss = ABSOLUTE(.);
    *(.bss .bss.*)
    *(.gnu.linkonce.b.*)
    *(COMMON)
    . = ALIGN(64);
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
