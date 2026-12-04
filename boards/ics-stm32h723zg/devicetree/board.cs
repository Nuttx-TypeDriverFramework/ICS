using CSConfig.Hardware;
using CSConfig.NuttX.Families;
using CSConfig.NuttX.Families.Usb;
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
        FmcSource = FmcClockSource.D1Hclk,

        // ICS V1.3 (Embedded FS Device, no LSE): HSI48 + automatic CRS USB1 SOF sync,
        // leaving PLL3 completely free for LTDC / SAI / SPI peripherals.
        UsbSource = UsbClockSource.Hsi48,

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

    // V1.3 C# NativeAOT hardware carries 64 MB OCTOSPI1 NOR XIP (0x90000000).
    // Populated U9 (32 MB W9825G6KH-6I on FMC SDRAM Bank 1, 0xC0000000) is declared
    // below as sdram0 and automatically contributes its FMC_SDRAM1 memory window;
    // U2 (Bank 2) is DNP on V1.3.
    public override IReadOnlyList<MemoryWindow> ExternalMemoryWindows =>
    [
        new("OCTOSPI1",   0x90000000UL, 0x90000000UL, 64UL * 1024UL * 1024UL,
            1UL << (int)PartSelection.MdmaMasterId, MemoryAccess.ReadExecute,
            CachePolicy.WriteThrough, H723.CacheLineBytes),
    ];

    public override IEnumerable<IDeviceNode> Devices
    {
        get
        {
            // V1.3 schematic CN2 (USB Type-B FS Device): PA11 DM / PA12 DP, no VBUS sense pin.
            // Starts soft-disconnected after probe(); application calls os_usb_dev_connect() explicitly.
            var usb0 = Stm32H7UsbDev.CreateFs(
                "usb0", H723, ClockPlan, H723.USB1_OTG_HS,
                dm: H723.PA11, dp: H723.PA12,
                vbusSensing: false,
                transport: TransportMode.Dma,
                identity: new UsbDeviceIdentity(
                    VendorId: 0x1209,
                    ProductId: 0x7230,
                    BcdDevice: 0x0101,
                    Manufacturer: "ICS Industrial",
                    Product: "ICS H723 Composite Device",
                    DefaultSerial: "ICS-H723-000000",
                    MaxPowerMa: 250,
                    SelfPowered: true));

            return
            [
                // V1.3 schematic U9 (W9825G6KH-6I, 32 MB 16-bit SDRAM on FMC Bank 1 @ 100 MHz SDCLK = PLL2R 200 MHz / 2).
                // RAM_D8/D9 are wired to PA4/PA5; RAM_SDNE0/RAM_SDCKE0 are wired to PC2_C/PC3_C analog-switch pads.
                Stm32H7FmcSdram.Create16Bit(
                    "sdram0", H723, ClockPlan, H723.FMC,
                    bank: FmcSdramBank.Bank1,
                    address:
                    [
                        H723.PF0,  H723.PF1,  H723.PF2,  H723.PF3,  H723.PF4,  H723.PF5,
                        H723.PF12, H723.PF13, H723.PF14, H723.PF15, H723.PG0,  H723.PG1,
                        H723.PG2
                    ],
                    bankAddress: [H723.PG4, H723.PG5],
                    data:
                    [
                        H723.PD14, H723.PD15, H723.PD0,  H723.PD1,
                        H723.PE7,  H723.PE8,  H723.PE9,  H723.PE10,
                        H723.PA4,  H723.PA5,  H723.PE13, H723.PE14,
                        H723.PE15, H723.PD8,  H723.PD9,  H723.PD10
                    ],
                    byteMasks: [H723.PE0, H723.PE1],
                    sdclk: H723.PG8, sdcke: H723.PC3_C, sdne: H723.PC2_C,
                    sdnras: H723.PF11, sdncas: H723.PG15, sdnwe: H723.PC0,
                    columnBits: 9, rowBits: 13, internalBanks: 4,
                    timing: new FmcSdramTiming(
                        LoadToActive: 2, ExitSelfRefresh: 8, SelfRefresh: 5,
                        RowCycle: 7, WriteRecovery: 3, RpDelay: 2, RcdDelay: 2),
                    sdClockDivider: 3, casLatency: 3, readBurst: true, readPipeDelay: 1,
                    refreshPeriodMs: 64, autoRefreshNum: 8,
                    cachePolicy: CachePolicy.WriteBack, allowExecute: false, addToHeap: true),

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

                // 4-in-1 USB 2.0 Composite Device: CDC-ACM + Vendor Bulk (WinUSB) + CDC-NCM + MSC Card Reader
                usb0,

                UsbSerialFunction.Create(
                    "usb_cdc0", parent: usb0,
                    interfaceName: "ICS Debug VCOM",
                    rxRingBytes: 2048, txBufBytes: 512, requireDtr: false),

                UsbBulkFunction.Create(
                    "usb_bulk0", parent: usb0,
                    interfaceName: "ICS HighSpeed Bulk",
                    winUsbInterfaceGuid: "{7B8F4C10-5E21-4A92-9D17-8B3F2201C723}",
                    rxBufBytes: 2048, txBufBytes: 2048),

                UsbNetFunction.CreateNcm(
                    "usb_net0", parent: usb0,
                    interfaceName: "ICS USB Ethernet (NCM)",
                    macAddress: "02:49:43:53:72:30",
                    ntbInMaxBytes: 2048, ntbOutMaxBytes: 2048,
                    netifPrefix: "usb"),

                UsbMscFunction.Create(
                    "usb_msc0", parent: usb0,
                    interfaceName: "ICS Card Reader",
                    vendorStr: "ICS     ",
                    productStr: "SD Card Reader  ",
                    revisionStr: "1.00",
                    ioBufSectors: 64)
            ];
        }
    }

    public override Aliases Aliases => new()
    {
        ["debug"] = "uart0",
        ["modbus"] = "uart1",
        ["sdcard"] = "sd0",
        ["usb0"] = "usb0",
        ["usb_cdc0"] = "usb_cdc0",
        ["usb_bulk0"] = "usb_bulk0",
        ["usb_net0"] = "usb_net0",
        ["usb_msc0"] = "usb_msc0"
    };

    public override Chosen Chosen => new() { Console = "uart0" };

    public override FirmwareDecl Firmware => new()
    {
        Dtb = DtbPartition.Flash(address: 0x080E0000, size: 32 * 1024),
        Baseline = "configs/nsh/defconfig",
        AlsoSupport =
        [
            Stm32H7Spi.Support(maxDevices: 1, transport: TransportMode.Dma),
            W25qxx.Support(maxDevices: 1)
        ],
        // Reserve HS-sized storage budgets so ULPI HS derived boards share this exact firmware (Gate 1).
        Capacity =
        [
            UsbSerialFamily.Max(devices: 1, storageBytes: 3072),
            UsbMscFamily.Max(devices: 1, storageBytes: 33280)
        ],
        // USB aliases are optional so derived boards without USB (e.g. derived/board_b.cs) share the firmware.
        OptionalAliases =
        [
            ("storage", MtdFamily.Ref),
            ("usb0", UsbDevFamily.Ref),
            ("usb_cdc0", UsbSerialFamily.Ref),
            ("usb_bulk0", UsbBulkFamily.Ref),
            ("usb_net0", UsbNetFamily.Ref),
            ("usb_msc0", UsbMscFamily.Ref)
        ]
    };
}
