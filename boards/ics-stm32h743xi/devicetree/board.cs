using CSConfig.Hardware;
using CSConfig.NuttX.Families;
using CSConfig.NuttX.Families.Usb;
using ST.STM32.STM32H7;
using ST.STM32.STM32H7.Host;
using ST.STM32.STM32H7.STM32H743;

namespace ICS.Boards;

public sealed class IcsStm32H743XiBoard : BoardDefinition
{
    internal static readonly PartSelection H743 = STM32H743XIH6.Chip;

    // 25 MHz HSE -> 480 MHz SYSCLK (VOS0, LdoOnly), 240 MHz HCLK, 120 MHz APB1/2/3/4.
    // PLL2R = 200 MHz -> 100.0 MHz FMC SDCLK (DS12110 ceiling) & 200 MHz SDMMC kernel clock.
    // HSI48 + CRS drives USB2_OTG_FS, leaving PLL3 completely free for Stm32H7Pll3Solver
    // auto-solve (ZERO manual Pll3M/N/R).
    internal static readonly Stm32H7ClockPlanAdapter ClockPlan = Stm32H7Clock.From(new H743ClockPlan
    {
        HseCrystalHz = 25_000_000,
        SupplyMode = H743SupplyMode.LdoOnly,
        Pll1Source = Pll1ClockSource.HseCrystal,
        Pll1M = 5,
        Pll1N = 192,
        Pll1P = 2,
        Pll1Q = 4,
        SystemSource = SystemClockSource.Pll1P,
        CpuDivider = 1,
        AhbDivider = 2,
        Apb1Divider = 2,
        Apb2Divider = 2,
        Apb3Divider = 2,
        Apb4Divider = 2,
        Pll2M = 5,
        Pll2N = 80,
        Pll2R = 2,
        FmcSource = FmcClockSource.Pll2R,
        SdmmcSource = SdmmcClockSource.Pll2R,
        I2c1235Source = I2c1235ClockSource.Hsi,
        I2c4Source = I2c4ClockSource.Hsi,
        UsbSource = UsbClockSource.Hsi48,
        HasLseCrystal = true
    });

    // 7" IPS WKS70WSV078-WCT parallel RGB888 panel (1024x600 @ 60 Hz, 51.2 MHz typ PCLK).
    internal static readonly RgbPanel Wks70Wsv078Wct = new(
        Name: "WKS70WSV078-WCT",
        Width: 1024,
        Height: 600,
        Hsw: 20,
        Hbp: 140,
        Hfp: 160,
        Vsh: 3,
        Vbp: 20,
        Vfp: 12,
        PclkMinHz: 40_800_000u,
        PclkTypHz: 51_200_000u,
        PclkMaxHz: 67_200_000u,
        DefaultFormat: DisplayPixelFormat.Rgb888,
        HsyncPolarity: DisplaySignalPolarity.ActiveLow,
        VsyncPolarity: DisplaySignalPolarity.ActiveLow,
        DePolarity: DisplaySignalPolarity.ActiveLow,
        PixelClockEdge: DisplayPixelClockEdge.SampleRising,
        ResetPulseMs: 10,
        ResetSettleMs: 120,
        PowerOnBlankFrames: 2);

    // Core Board V1.1 40-pin FPC LCD1 24-bit RGB888 wiring (all 28 signals AF14, zero conflicts).
    internal static readonly Stm32H7LtdcPins CoreV11Lcd1Pins = Stm32H7LtdcPins.Rgb888(
        red:
        [
            H743.PI15, H743.PJ0, H743.PJ1, H743.PJ2,
            H743.PJ3,  H743.PJ4, H743.PJ5, H743.PJ6
        ],
        green:
        [
            H743.PJ7,  H743.PJ8, H743.PJ9, H743.PJ10,
            H743.PJ11, H743.PK0, H743.PK1, H743.PK2
        ],
        blue:
        [
            H743.PJ12, H743.PJ13, H743.PJ14, H743.PJ15,
            H743.PK3,  H743.PK4,  H743.PK5,  H743.PK6
        ],
        pclk:  H743.PI14,
        hsync: H743.PI12,
        vsync: H743.PI13,
        den:   H743.PK7);

    public override string Name => "ics-stm32h743xi";
    public override IChip Chip => H743;
    public override IClockPlan Clock => ClockPlan;

    public override IEnumerable<IDeviceNode> Devices
    {
        get
        {
            // TIM3 fixed 20 kHz host for LCD backlight PWM (BL_CTR = PB0 / TIM3_CH3, MP3202DJ active-high).
            var tim3 = Stm32H7Tim.Create(
                "tim3", H743, ClockPlan, H743.TIM3,
                periodNs: PwmFamily.FreqHz(20_000),
                periodPolicy: PwmPeriodPolicy.Fixed);

            var bl0 = Stm32H7Pwm.Create(
                "bl0", parent: tim3, channel: TimChannel.Ch3, pin: H743.PB0,
                polarity: PwmPolarity.ActiveHigh,
                idleLevel: PwmIdleLevel.Low);

            // Core Board V1.1 Type-C USB2_OTG_FS (PA11 DM / PA12 DP, embedded FS PHY, no VBUS sense).
            var usb0 = Stm32H7UsbDev.CreateFs(
                "usb0", H743, ClockPlan, H743.USB2_OTG_FS,
                dm: H743.PA11, dp: H743.PA12,
                vbusSensing: false,
                transport: TransportMode.Dma,
                identity: new UsbDeviceIdentity(
                    VendorId: 0x1209,
                    ProductId: 0x7430,
                    BcdDevice: 0x0101,
                    Manufacturer: "ICS Industrial",
                    Product: "ICS H743 Composite Device",
                    DefaultSerial: "ICS-H743-000000",
                    MaxPowerMa: 250,
                    SelfPowered: true));

            return
            [
                // Stage 10: U2 IS42S32800J-7BLI 32 MB 32-bit SDRAM on FMC Bank 2 @ 0xD0000000
                // (100 MHz SDCLK = PLL2R 200 MHz / 2, CL=2, 9-bit col / 12-bit row / 4 internal banks).
                // Automatically contributes FMC_SDRAM2 (0xD0000000, 32 MB) with LTDC master reachability;
                // Path-B runtime software registers sdram_heap via os_dma_register_heap().
                Stm32H7FmcSdram.Create32Bit(
                    "sdram0", H743, ClockPlan, H743.FMC,
                    bank: FmcSdramBank.Bank2,
                    address:
                    [
                        H743.PF0,  H743.PF1,  H743.PF2,  H743.PF3,  H743.PF4,  H743.PF5,
                        H743.PF12, H743.PF13, H743.PF14, H743.PF15, H743.PG0,  H743.PG1
                    ],
                    bankAddress: [H743.PG4, H743.PG5],
                    data:
                    [
                        H743.PD14, H743.PD15, H743.PD0,  H743.PD1,
                        H743.PE7,  H743.PE8,  H743.PE9,  H743.PE10,
                        H743.PE11, H743.PE12, H743.PE13, H743.PE14,
                        H743.PE15, H743.PD8,  H743.PD9,  H743.PD10,
                        H743.PH8,  H743.PH9,  H743.PH10, H743.PH11,
                        H743.PH12, H743.PH13, H743.PH14, H743.PH15,
                        H743.PI0,  H743.PI1,  H743.PI2,  H743.PI3,
                        H743.PI6,  H743.PI7,  H743.PI9,  H743.PI10
                    ],
                    byteMasks: [H743.PE0, H743.PE1, H743.PI4, H743.PI5],
                    sdclk: H743.PG8, sdcke: H743.PH7, sdne: H743.PH6,
                    sdnras: H743.PF11, sdncas: H743.PG15, sdnwe: H743.PC0,
                    columnBits: 9, rowBits: 12, internalBanks: 4,
                    timing: new FmcSdramTiming(
                        LoadToActive: 2, ExitSelfRefresh: 8, SelfRefresh: 5,
                        RowCycle: 7, WriteRecovery: 3, RpDelay: 2, RcdDelay: 2),
                    sdClockDivider: 2, casLatency: 2, readBurst: true, readPipeDelay: 1,
                    refreshPeriodMs: 64, autoRefreshNum: 8,
                    cachePolicy: CachePolicy.WriteBack, allowExecute: true),

                // Stage 30: COM Type-C + U6 CH340X -> USART1 (PA9 TX / PA10 RX, 115200 8N1, DMA1 S0/S1).
                Stm32H7Uart.Create(
                    "uart0", H743, ClockPlan, H743.USART1, tx: H743.PA9, rx: H743.PA10,
                    line: UartFamily.Line(115200), rxMode: UartRx.Raw(),
                    txTransport: TransportMode.Dma, rxTransport: TransportMode.Dma,
                    rxDma: H743.DMA1.Stream0, txDma: H743.DMA1.Stream1),

                // Stage 20/30: PWM backlight (20 kHz TIM3_CH3 on PB0, idle LOW to prevent boot flash).
                tim3,
                bl0,

                // Stage 30: 24-bit RGB888 LTDC on 40-pin LCD1 -> 7" IPS WKS70WSV078-WCT (1024x600 @ 60 Hz).
                // Note: PH5 (LCD_RST) is wired on the Core Board V1.1 LCD1 baseboard header, but the
                // WKS70WSV078-WCT panel leaves LCD_RST NC internally, so resetPin is omitted (null).
                Stm32H7Ltdc.Create(
                    "lcd0", H743, ClockPlan, H743.LTDC,
                    panel: Wks70Wsv078Wct,
                    pins: CoreV11Lcd1Pins,
                    backlight: DisplayBacklight.Pwm(bl0),
                    resetPin: null,
                    nvicPriority: 10),

                // Stage 30: On-chip DMA2D (Chrom-ART v2) 2D raster accelerator (HCLK3 240 MHz, AXI INI5 QoS=0).
                Stm32H7Dma2d.Create("gfx0", H743, H743.DMA2D),

                // Stage 20: Board RGB LEDs (common-anode: LED0=PA3 green, LED1=PB1 blue, active-low)
                // and tactile buttons (KEY0=PA8, WKUP=PA2, active-low with pull-up + EXTI).
                Stm32H7Gpio.Led("led0", H743, H743.PA3, activeLow: true, initialOn: false),
                Stm32H7Gpio.Led("led1", H743, H743.PB1, activeLow: true, initialOn: false),
                Stm32H7Gpio.Button("key0", H743, H743.PA8,
                    activeLow: true, pull: GpioPull.Up, enableIrq: true, debounceMs: 20, irqPriority: 10),
                Stm32H7Gpio.Button("wkup", H743, H743.PA2,
                    activeLow: true, pull: GpioPull.Up, enableIrq: true, debounceMs: 20, irqPriority: 10),

                // Stage 30: I2C2 (PB10 SCL / PB11 SDA, 400 kHz) -> FT5446U capacitive touch bus.
                Stm32H7I2c.Create(
                    "i2c2", H743, ClockPlan, H743.I2C2,
                    scl: H743.PB10, sda: H743.PB11,
                    speedHz: 400_000,
                    pullUp: I2cPullUp.External,
                    riseTimeNs: 100, fallTimeNs: 20,
                    transport: TransportMode.Dma,
                    rxDma: H743.DMA1.Stream2, txDma: H743.DMA1.Stream3,
                    autoRecover: true),

                // Stage 30: I2C4 (PD12 SCL / PD13 SDA, 400 kHz, D3 domain) -> U10 BL24C16F 2 KB EEPROM.
                Stm32H7I2c.Create(
                    "i2c4", H743, ClockPlan, H743.I2C4,
                    scl: H743.PD12, sda: H743.PD13,
                    speedHz: 400_000,
                    pullUp: I2cPullUp.External,
                    riseTimeNs: 100, fallTimeNs: 20,
                    transport: TransportMode.Irq,
                    autoRecover: true),

                // Stage 30: MicroSD card slot -> SDMMC1 4-bit IDMA (PC8..PC12, PD2; no CD pin).
                // Note: DCMI shares PC8/PC9/PC11 and is intentionally omitted to avoid pin conflict.
                Stm32H7Sdmmc.Create4Bit(
                    "sd0", H743, ClockPlan, H743.SDMMC1,
                    ck: H743.PC12, cmd: H743.PD2,
                    d0: H743.PC8, d1: H743.PC9, d2: H743.PC10, d3: H743.PC11,
                    cd: null,
                    maxHz: 50_000_000u,
                    media: SdmmcMediaPolicy.SdOnly,
                    transport: TransportMode.Dma,
                    bounceSectors: 8u,
                    vfsPath: "/dev/sd0"),

                // Stage 30/40: USB OTG FS composite device (CDC-ACM VCOM + CDC-NCM Ethernet).
                usb0,

                UsbSerialFunction.Create(
                    "usb_cdc0", parent: usb0,
                    interfaceName: "ICS Debug VCOM",
                    rxRingBytes: 2048, txBufBytes: 512, requireDtr: false),

                UsbNetFunction.CreateNcm(
                    "usb_net0", parent: usb0,
                    interfaceName: "ICS USB Ethernet (NCM)",
                    macAddress: "02:49:43:53:74:30",
                    ntbInMaxBytes: 2048, ntbOutMaxBytes: 2048,
                    netifPrefix: "usb")
            ];
        }
    }

    public override Aliases Aliases => new()
    {
        ["debug"] = "uart0",
        ["display"] = "lcd0",
        ["gfx2d"] = "gfx0",
        ["bl0"] = "bl0",
        ["led0"] = "led0",
        ["led1"] = "led1",
        ["key0"] = "key0",
        ["wkup"] = "wkup",
        ["i2c2"] = "i2c2",
        ["i2c4"] = "i2c4",
        ["sdcard"] = "sd0",
        ["usb0"] = "usb0",
        ["usb_cdc0"] = "usb_cdc0",
        ["usb_net0"] = "usb_net0"
    };

    public override Chosen Chosen => new() { Console = "uart0" };

    public override FirmwareDecl Firmware => new()
    {
        // Top 128 KB flash sector of STM32H743XI 2 MB Dual-Bank Flash (0x08000000..0x08200000).
        Dtb = DtbPartition.Flash(address: 0x081E0000, size: 128 * 1024),
        // Non-console aliases are optional so derived boards (headless or alternate panel) share this firmware.
        OptionalAliases =
        [
            ("display", DisplayFamily.Ref),
            ("gfx2d", Gfx2dFamily.Ref),
            ("bl0", PwmFamily.Ref),
            ("led0", GpioFamily.Ref),
            ("led1", GpioFamily.Ref),
            ("key0", GpioFamily.Ref),
            ("wkup", GpioFamily.Ref),
            ("i2c2", I2cFamily.Ref),
            ("i2c4", I2cFamily.Ref),
            ("sdcard", BlockFamily.Ref),
            ("usb0", UsbDevFamily.Ref),
            ("usb_cdc0", UsbSerialFamily.Ref),
            ("usb_net0", UsbNetFamily.Ref)
        ]
    };
}
