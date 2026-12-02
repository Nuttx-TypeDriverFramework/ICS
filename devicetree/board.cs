using CSConfig.Hardware;
using CSConfig.NuttX.Families;
using ST.STM32.STM32H7;
using ST.STM32.STM32H7.Host;
using ST.STM32.STM32H7.STM32H723;
using Winbond.Devices.W25qxx;

namespace ICS.Boards;

public sealed class IcsStm32H723ZgBoard : BoardDefinition
{
    internal static readonly PartSelection H723 = STM32H723ZGT6.Chip;

    internal static readonly Stm32H7ClockPlanAdapter ClockPlan = Stm32H7Clock.From(new H723ClockPlan
    {
        HseCrystalHz = 8_000_000,
        Pll1Source = Pll1ClockSource.HseCrystal,
        Pll1M = 4,
        Pll1N = 275,
        Pll1P = 1,
        Pll2M = 4,
        Pll2N = 200,
        Pll2R = 2,
        SdmmcSource = SdmmcClockSource.Pll2R,
        SystemSource = SystemClockSource.Pll1P,
        CpuDivider = 1,
        AhbDivider = 2,
        Apb1Divider = 2,
        Apb2Divider = 2,
        Apb3Divider = 2,
        Apb4Divider = 2
    });

    public override string Name => "ics-stm32h723zg";
    public override IChip Chip => H723;
    public override IClockPlan Clock => ClockPlan;

    // V1.3 C# NativeAOT hardware carries 64 MB OCTOSPI1 NOR XIP (0x90000000),
    // 32 MB U9 W9825G6KH-6I on FMC SDRAM Bank 1 (RAM_SDNE0 -> 0xC0000000), and
    // 32 MB U2 footprint on FMC SDRAM Bank 2 (RAM_SDNE1 -> 0xD0000000).
    // D2 DMA1/DMA2 bounce cleanly via AXI SRAM.
    public override IReadOnlyList<MemoryWindow> ExternalMemoryWindows =>
    [
        new("OCTOSPI1",   0x90000000UL, 0x90000000UL, 64UL * 1024UL * 1024UL,
            1UL << (int)PartSelection.MdmaMasterId, MemoryAccess.ReadExecute,
            CachePolicy.WriteThrough, H723.CacheLineBytes),
        new("FMC_SDRAM1", 0xC0000000UL, 0xC0000000UL, 32UL * 1024UL * 1024UL,
            1UL << (int)PartSelection.MdmaMasterId, MemoryAccess.ReadWriteExecute,
            CachePolicy.WriteBack, H723.CacheLineBytes),
        new("FMC_SDRAM2", 0xD0000000UL, 0xD0000000UL, 32UL * 1024UL * 1024UL,
            1UL << (int)PartSelection.MdmaMasterId, MemoryAccess.ReadWriteExecute,
            CachePolicy.WriteBack, H723.CacheLineBytes),
    ];

    public override IEnumerable<IDeviceNode> Devices =>
    [
        // V1.3 schematic CN1 J-Link VCOM (Pin 17 PA9 TX / Pin 5 PA10 RX) -> circular DMA1 S0/S1.
        Stm32H7Uart.Create(
            "uart0", H723, ClockPlan, H723.USART1, tx: H723.PA9, rx: H723.PA10,
            line: UartFamily.Line(115200), rxMode: UartRx.Raw(),
            txTransport: TransportMode.Dma, rxTransport: TransportMode.Dma,
            rxDma: H723.DMA1.Stream0, txDma: H723.DMA1.Stream1),

        // V1.3 schematic header H3 auxiliary UART (USART2: PD5 TX / PA3 RX) -> circular DMA1 S2/S3.
        Stm32H7Uart.Create(
            "uart1", H723, ClockPlan, H723.USART2, tx: H723.PD5, rx: H723.PA3,
            line: UartFamily.Line(115200), rxMode: UartRx.Raw(),
            txTransport: TransportMode.Dma, rxTransport: TransportMode.Dma,
            rxDma: H723.DMA1.Stream2, txDma: H723.DMA1.Stream3),

        // V1.3 schematic CARD1 (TF-15x15 microSD slot) -> SDMMC2 4-bit IDMA + /dev/sd0 VFS block node.
        // Fixed 3.3V supply without external 1.8V transceiver: 3.3V High-Speed ceiling 50 MHz.
        Stm32H7Sdmmc.Create4Bit(
            "sd0", H723, ClockPlan, H723.SDMMC2,
            ck: H723.PD6, cmd: H723.PA0,
            d0: H723.PB14, d1: H723.PB15, d2: H723.PG11, d3: H723.PG12,
            cd: H723.PD12, cdActiveLow: true,
            maxHz: 50_000_000u,
            media: SdmmcMediaPolicy.SdOnly,
            transport: TransportMode.Dma,
            bounceSectors: 8u,
            vfsPath: "/dev/sd0"),
    ];

    public override Aliases Aliases => new()
    {
        ["debug"] = "uart0",
        ["modbus"] = "uart1",
        ["sdcard"] = "sd0"
    };

    public override Chosen Chosen => new() { Console = "uart0" };

    public override FirmwareDecl Firmware => new()
    {
        Dtb = DtbPartition.Flash(address: 0x080E0000, size: 16 * 1024),
        Baseline = "configs/nsh/defconfig",
        AlsoSupport =
        [
            Stm32H7Spi.Support(maxDevices: 1, transport: TransportMode.Dma),
            W25qxx.Support(maxDevices: 1)
        ],
        OptionalAliases =
        [
            ("storage", MtdFamily.Ref)
        ]
    };
}
