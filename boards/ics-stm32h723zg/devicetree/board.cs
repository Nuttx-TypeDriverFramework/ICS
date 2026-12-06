using CSConfig.Hardware;
using CSConfig.NuttX.Families;
using CSConfig.NuttX.Families.Usb;
using Motorcomm.Devices.Yt8512h;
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
        Pll2P = 8,
        Pll2Q = 5,
        Pll2R = 2,
        SdmmcSource = SdmmcClockSource.Pll2R,
        AdcSource = AdcClockSource.Pll2P,
        FdcanSource = FdcanClockSource.Pll2Q,
        FmcSource = FmcClockSource.D1Hclk,
        OspiSource = OspiClockSource.Pll2R,
        I2c1235Source = I2c1235ClockSource.Hsi,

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

    // External memory windows (FMC_SDRAM1 0xC0000000 32 MB and OCTOSPI1 0x90000000 64 MB)
    // are automatically contributed by sdram0 and ospi0 via IMemoryWindowContributor.
    // SDRAM heap partitioning is purely a runtime policy (Path B: os_dma_register_heap).
    // U2 (FMC Bank 2) is DNP on V1.3.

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

            var tim3 = Stm32H7Tim.Create(
                "tim3", H723, ClockPlan, H723.TIM3,
                periodNs: PwmFamily.FreqHz(20_000),
                periodPolicy: PwmPeriodPolicy.Fixed);

            var tim4 = Stm32H7Tim.Create(
                "tim4", H723, ClockPlan, H723.TIM4,
                periodNs: PwmFamily.FreqHz(1_000),
                periodPolicy: PwmPeriodPolicy.Mutable);

            var adc3 = Stm32H7Adc.Create(
                "adc3", H723, ClockPlan, H723.ADC3,
                resolution: AdcResolution.Bits12,
                vref: AdcVref.External(3300),
                transport: TransportMode.Dma,
                dma: H723.BDMA.Channel0);

            var tim6 = Stm32H7Tim.CreateTrigger(
                "tim6", H723, ClockPlan, H723.TIM6,
                sampleHz: 20_000);

            // V1.3 schematic U7.21 RMII1_RST_ETH (PF10, active-low, released = physical HIGH with zero boot glitch).
            var phyRst = Stm32H7Gpio.ResetPin(
                "phy_rst", H723, H723.PF10, activeLow: true, assertedInitially: false);

            // V1.3 schematic U7 YT8512H 100M RMII Ethernet MAC (D2_SRAM 32B descriptor rings: 8 RX + 4 TX = 18,816 B).
            var eth0 = Stm32H7Eth.CreateRmii(
                "eth0", H723, ClockPlan, H723.ETH,
                mdc: H723.PC1, mdio: H723.PA2,
                refClk: H723.PA1, crsDv: H723.PA7,
                rxd0: H723.PC4, rxd1: H723.PC5,
                txEn: H723.PB11, txd0: H723.PG13, txd1: H723.PG14,
                rxDescriptors: 8, txDescriptors: 4,
                macAddress: null,
                netifPrefix: "eth",
                nvicPriority: 9);

            // Chip-independent Motorcomm YT8512H PHY (PHYADDR=1, Stage 40 reset + PHYID=0x00000128 -> attach eth0).
            var phy0 = Yt8512h.Create(
                "phy0", parent: eth0,
                phyAddress: 1,
                resetPin: phyRst,
                autoNegotiate: true,
                pollIntervalMs: 500);

            return
            [
                // V1.3 schematic U9 (W9825G6KH-6I, 32 MB 16-bit SDRAM on FMC Bank 1 @ 91.67 MHz SDCLK = D1Hclk 275 MHz / 3).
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
                    cachePolicy: CachePolicy.WriteBack, allowExecute: true),

                // V1.3 schematic U13 W25Q512JVEIQ (64 MB Quad-SPI NOR Flash @ 100 MHz = PLL2R 200 MHz / 2).
                // Automatically contributes the OCTOSPI1 (0x90000000, 64 MB) memory window via IMemoryWindowContributor.
                Stm32H7OspiFlash.CreateQuad(
                    "ospi0", H723, ClockPlan, H723.OCTOSPI1,
                    ncs: H723.PG6, clk: H723.PB2,
                    io0: H723.PF8, io1: H723.PF9, io2: H723.PF7, io3: H723.PF6,
                    profile: ToOspiNorProfile(W25qxxNorSpec.W25Q512JV),
                    maxHz: 100_000_000,
                    sampleShiftingHalfCycle: true,
                    allowXipExecute: true,
                    transport: TransportMode.Irq,
                    nvicPriority: 10),

                // Stage 30: On-chip DMA2D (Chrom-ART v2) headless 2D raster accelerator (HCLK3 275 MHz, AXI INI5 QoS=0).
                Stm32H7Dma2d.Create("gfx0", H723, H723.DMA2D),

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
                    ioBufSectors: 64),

                // V1.3 schematic board LEDs (LED2/3/4 on PE3/PE4/PE5, high-active) and button (SW2 on PE2, active-low + EXTI2).
                Stm32H7Gpio.Led("led0", H723, H723.PE3, activeLow: false, initialOn: false),
                Stm32H7Gpio.Led("led1", H723, H723.PE4, activeLow: false, initialOn: false),
                Stm32H7Gpio.Led("led2", H723, H723.PE5, activeLow: false, initialOn: false),
                Stm32H7Gpio.Button("key0", H723, H723.PE2,
                    activeLow: true, pull: GpioPull.Up, enableIrq: true, debounceMs: 20, irqPriority: 10),

                // V1.3 schematic U7.21 RMII1_RST_ETH (PF10) + RMII ETH MAC (eth0) + YT8512H PHY (phy0).
                phyRst,
                eth0,
                phy0,

                // V1.3 schematic Header H1.5 (PE6) / H1.6 (PE11) interference-free GPIO loopback pair (EXTI11).
                Stm32H7Gpio.Output("gpio_out0", H723, H723.PE6, drive: GpioDrive.PushPull, activeLow: false, initialActive: false),
                Stm32H7Gpio.Input("gpio_in0", H723, H723.PE11,
                    activeLow: false, pull: GpioPull.Down, enableIrq: true, debounceMs: 0, irqPriority: 10),

                // V1.3 schematic Header H1.9 (PA8 SCL) / H4.4 (PC9 SDA) -> I2C3 @ 400 kHz Fast Mode + DMA1 S4/S5.
                Stm32H7I2c.Create(
                    "i2c3", H723, ClockPlan, H723.I2C3,
                    scl: H723.PA8, sda: H723.PC9,
                    speedHz: 400_000,
                    pullUp: I2cPullUp.External,
                    riseTimeNs: 100, fallTimeNs: 20,
                    transport: TransportMode.Dma,
                    rxDma: H723.DMA1.Stream4, txDma: H723.DMA1.Stream5,
                    autoRecover: true),

                // V1.3 schematic Header H4.1 (PC6, TIM3_CH1) & H4.2 (PC7, TIM3_CH2) -> shared fixed-frequency 20 kHz TIM3 host.
                tim3,
                Stm32H7Pwm.Create(
                    "pwm0", parent: tim3, channel: TimChannel.Ch1, pin: H723.PC6,
                    polarity: PwmPolarity.ActiveHigh, idleLevel: PwmIdleLevel.Low),
                Stm32H7Pwm.Create(
                    "pwm1", parent: tim3, channel: TimChannel.Ch2, pin: H723.PC7,
                    polarity: PwmPolarity.ActiveHigh, idleLevel: PwmIdleLevel.Low),

                // V1.3 schematic Header H5.6 (PD13, TIM4_CH2) -> exclusive mutable-frequency 1 kHz TIM4 host.
                tim4,
                Stm32H7Pwm.Create(
                    "pwm2", parent: tim4, channel: TimChannel.Ch2, pin: H723.PD13,
                    polarity: PwmPolarity.ActiveHigh, idleLevel: PwmIdleLevel.Low),

                // On-chip ADC3 (12-bit D3 domain, f_ADC = 25 MHz) internal diagnostic channels (zero external pins).
                adc3,
                Stm32H7AdcChannel.Internal("ain_vrefint", parent: adc3, AdcInternalInput.VrefInt, minSampleNs: 5_000),
                Stm32H7AdcChannel.Internal("ain_chip_temp", parent: adc3, AdcInternalInput.TempSensor, minSampleNs: 10_000),
                Stm32H7AdcChannel.Internal("ain_vbat_div4", parent: adc3, AdcInternalInput.VbatDiv4, minSampleNs: 10_000),

                // V1.3 schematic Header PA6 (ADC1_INP3) + PB1 (ADC1_INP5) -> 16-bit 20 kHz TIM6_TRGO + DMA1.S6 circular stream.
                tim6,
                Stm32H7AdcStream.Create(
                    "adc1_wave", H723, ClockPlan, H723.ADC1,
                    resolution: AdcResolution.Bits16,
                    vref: AdcVref.External(3300),
                    trigger: AdcTrigger.TimTrgo(tim6),
                    dma: H723.DMA1.Stream6,
                    ringFrames: 256,
                    channels:
                    [
                        AdcStreamChannel.SingleEnded(H723.PA6, minSampleNs: 300),
                        AdcStreamChannel.SingleEnded(H723.PB1, minSampleNs: 300)
                    ]),

                // V1.3 schematic U11/U12 dual CAN-FD transceivers (FDCAN1 PB9/PB8, FDCAN2 PB13/PB12 @ 80 MHz PLL2Q).
                // Shared 10 KB Message RAM auto-layout: can0 [0..927], can1 [928..1855] (1856 / 2559 words).
                Stm32H7Fdcan.Create(
                    "can0", H723, ClockPlan, H723.FDCAN1,
                    tx: H723.PB9, rx: H723.PB8,
                    nominalBps: 500_000, dataBps: 2_000_000,
                    nominalSamplePointPermille: 800, dataSamplePointPermille: 750,
                    maxPayloadBytes: 64,
                    stdFilters: 32, extFilters: 16,
                    hwRxFifo0Depth: 32, hwTxFifoDepth: 16,
                    swRxRingFrames: 64,
                    mode: CanMode.Normal,
                    txMode: CanTxMode.Fifo,
                    isoMode: true,
                    nvicPriority: 8),

                Stm32H7Fdcan.Create(
                    "can1", H723, ClockPlan, H723.FDCAN2,
                    tx: H723.PB13, rx: H723.PB12,
                    nominalBps: 500_000, dataBps: 2_000_000,
                    nominalSamplePointPermille: 800, dataSamplePointPermille: 750,
                    maxPayloadBytes: 64,
                    stdFilters: 32, extFilters: 16,
                    hwRxFifo0Depth: 32, hwTxFifoDepth: 16,
                    swRxRingFrames: 64,
                    mode: CanMode.Normal,
                    txMode: CanTxMode.Fifo,
                    isoMode: true,
                    nvicPriority: 8)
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
        ["usb_msc0"] = "usb_msc0",
        ["led0"] = "led0",
        ["led1"] = "led1",
        ["led2"] = "led2",
        ["key0"] = "key0",
        ["phy_rst"] = "phy_rst",
        ["gpio_out0"] = "gpio_out0",
        ["gpio_in0"] = "gpio_in0",
        ["i2c3"] = "i2c3",
        ["pwm0"] = "pwm0",
        ["pwm1"] = "pwm1",
        ["pwm2"] = "pwm2",
        ["vrefint"] = "ain_vrefint",
        ["chip_temp"] = "ain_chip_temp",
        ["vbat_div4"] = "ain_vbat_div4",
        ["wave_in"] = "adc1_wave",
        ["can0"] = "can0",
        ["can1"] = "can1",
        ["eth0"] = "eth0",
        ["ospi0"] = "ospi0",
        ["gfx2d"] = "gfx0"
    };

    public override Chosen Chosen => new() { Console = "uart0" };

    public override FirmwareDecl Firmware => new()
    {
        Dtb = DtbPartition.Flash(address: 0x080E0000, size: 64 * 1024),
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
        // USB & GPIO aliases are optional so derived boards (e.g. derived/board_b.cs reusing PE2/PE4/PE5/PE6 for SPI4+W25Qxx) share the firmware.
        OptionalAliases =
        [
            ("storage", MtdFamily.Ref),
            ("usb0", UsbDevFamily.Ref),
            ("usb_cdc0", UsbSerialFamily.Ref),
            ("usb_bulk0", UsbBulkFamily.Ref),
            ("usb_net0", UsbNetFamily.Ref),
            ("usb_msc0", UsbMscFamily.Ref),
            ("led0", GpioFamily.Ref),
            ("led1", GpioFamily.Ref),
            ("led2", GpioFamily.Ref),
            ("key0", GpioFamily.Ref),
            ("phy_rst", GpioFamily.Ref),
            ("gpio_out0", GpioFamily.Ref),
            ("gpio_in0", GpioFamily.Ref),
            ("i2c3", I2cFamily.Ref),
            ("pwm0", PwmFamily.Ref),
            ("pwm1", PwmFamily.Ref),
            ("pwm2", PwmFamily.Ref),
            ("vrefint", AdcFamily.Ref),
            ("chip_temp", AdcFamily.Ref),
            ("vbat_div4", AdcFamily.Ref),
            ("wave_in", AdcStreamFamily.Ref),
            ("can0", CanFamily.Ref),
            ("can1", CanFamily.Ref),
            ("eth0", EthFamily.Ref),
            ("ospi0", MtdFamily.Ref),
            ("gfx2d", Gfx2dFamily.Ref)
        ]
    };

    private static OspiNorProfile ToOspiNorProfile(W25qxxNorSpec spec) => new(
        Name: spec.Name,
        ExpectedJedecId: spec.ExpectedJedecId,
        TotalBytes: spec.TotalBytes,
        EraseSize: spec.EraseSize,
        BlockEraseSize: spec.BlockEraseSize,
        PageSize: spec.PageSize,
        QuadReadCmd: spec.QuadReadCmd,
        QuadReadDummy: spec.QuadReadDummy,
        QuadProgCmd: spec.QuadProgCmd,
        SectorEraseCmd: spec.SectorEraseCmd,
        BlockEraseCmd: spec.BlockEraseCmd,
        VolatileQeWrite: spec.VolatileQeWrite,
        MaxHz: spec.MaxHz);
}
