using CSConfig.Hardware;
using CSConfig.NuttX.Families;
using CSConfig.NuttX.Families.Usb;
using Memory.Devices.At24cxx;
using Memory.Devices.W25qxx;
using Panels.Devices.Gt9xx;
using Panels.Presets;
using ST.STM32.STM32H7;
using ST.STM32.STM32H7.Host;
using ST.STM32.STM32H7.STM32H743;
using Timer = ST.STM32.STM32H7.Host.Timer;

namespace ICS.Boards;

public sealed class IcsStm32H743XiBoard : BoardDefinition
{
    internal static readonly PartSelection H743 = STM32H743XIH6.Chip;

    // Core Board V1.1 40-pin FPC LCD1 24-bit RGB888 wiring (all 28 signals AF14; format derived from 8/8/8).
    internal static readonly LtdcPins CoreV11Lcd1Pins = new()
    {
        Red   = [H743.PI15, H743.PJ0,  H743.PJ1,  H743.PJ2,  H743.PJ3,  H743.PJ4,  H743.PJ5,  H743.PJ6],
        Green = [H743.PJ7,  H743.PJ8,  H743.PJ9,  H743.PJ10, H743.PJ11, H743.PK0,  H743.PK1,  H743.PK2],
        Blue  = [H743.PJ12, H743.PJ13, H743.PJ14, H743.PJ15, H743.PK3,  H743.PK4,  H743.PK5,  H743.PK6],
        Pclk = H743.PI14, Hsync = H743.PI12, Vsync = H743.PI13, Den = H743.PK7,
    };

    public override string Name => "ics-stm32h743xi";
    public override IChip Chip => H743;

    // 25 MHz HSE -> 480 MHz SYSCLK (VOS0, LdoOnly), 240 MHz HCLK, 120 MHz APB1/2/3/4.
    // PLL2R = 200 MHz -> 100.0 MHz FMC SDCLK & 200 MHz SDMMC kernel clock.
    // HSI48 + CRS drives USB2_OTG_FS, leaving PLL3 free for Stm32H7Pll3Solver auto-solve.
    public override IClockPlan Clock { get; } = new H743ClockPlan
    {
        HseCrystalHz = 25_000_000,
        SupplyMode = H743SupplyMode.LdoOnly,
        Pll1Source = Pll1ClockSource.HseCrystal,
        Pll1M = 5, Pll1N = 192, Pll1P = 2, Pll1Q = 4,
        SystemSource = SystemClockSource.Pll1P,
        CpuDivider = 1, AhbDivider = 2,
        Apb1Divider = 2, Apb2Divider = 2, Apb3Divider = 2, Apb4Divider = 2,
        Pll2M = 5, Pll2N = 80, Pll2R = 2,
        FmcSource = FmcClockSource.Pll2R,
        QspiSource = QspiClockSource.Pll2R,
        SdmmcSource = SdmmcClockSource.Pll2R,
        I2c1235Source = I2c1235ClockSource.Hsi,
        I2c4Source = I2c4ClockSource.Hsi,
        UsbSource = UsbClockSource.Hsi48,
        HasLseCrystal = true,
    };

    public override IEnumerable<IDeviceNode> Devices
    {
        get
        {
            var bl0   = new Pwm("bl0", TimChannel.Ch3, H743.PB0);
            var tim6  = Tim.Trigger("tim6", H743.TIM6, sampleHz: 48_000);
            var tpInt = new Gpio("tp_int", H743.PB5.ActiveLow(), GpioMode.Input(GpioPull.Up, irq: new()));
            var tpRst = Gpio.Reset("tp_rst", H743.PB12.ActiveLow());
            return
            [
                // Stage 10: U2 IS42S32800J-7BLI 32 MB 32-bit SDRAM on FMC Bank 2 @ 0xD0000000
                // (BusWidth=32, RowBits=12, InternalBanks=4 derived automatically from pin lists).
                new FmcSdram("sdram0", H743.FMC, FmcSdramBank.Bank2)
                {
                    Address =
                    [
                        H743.PF0,  H743.PF1,  H743.PF2,  H743.PF3,  H743.PF4,  H743.PF5,
                        H743.PF12, H743.PF13, H743.PF14, H743.PF15, H743.PG0,  H743.PG1,
                    ],
                    BankAddress = [H743.PG4, H743.PG5],
                    Data =
                    [
                        H743.PD14, H743.PD15, H743.PD0,  H743.PD1,  H743.PE7,  H743.PE8,  H743.PE9,  H743.PE10,
                        H743.PE11, H743.PE12, H743.PE13, H743.PE14, H743.PE15, H743.PD8,  H743.PD9,  H743.PD10,
                        H743.PH8,  H743.PH9,  H743.PH10, H743.PH11, H743.PH12, H743.PH13, H743.PH14, H743.PH15,
                        H743.PI0,  H743.PI1,  H743.PI2,  H743.PI3,  H743.PI6,  H743.PI7,  H743.PI9,  H743.PI10,
                    ],
                    ByteMasks = [H743.PE0, H743.PE1, H743.PI4, H743.PI5],
                    Sdclk = H743.PG8, Sdcke = H743.PH7, Sdne = H743.PH6,
                    Sdnras = H743.PF11, Sdncas = H743.PG15, Sdnwe = H743.PC0,
                    ColumnBits = 9,
                    Timing = new(LoadToActive: 2, ExitSelfRefresh: 8, SelfRefresh: 5,
                        RowCycle: 7, WriteRecovery: 3, RpDelay: 2, RcdDelay: 2),
                    ReadPipeDelay = 1,
                    AllowExecute = true,
                },

                // Stage 10: Dual-Flash QUADSPI NOR (U3 + U4 2x W25Q256JV = 64 MB @ 100 MHz, XIP @ 0x90000000).
                new QspiFlash("qspi0", H743.QUADSPI)
                {
                    Ncs = H743.PG6, Clk = H743.PF10,
                    Wiring = QspiFlashWiring.DualFlash(
                        bank1: [H743.PF8, H743.PF9, H743.PF7, H743.PF6],
                        bank2: [H743.PH2, H743.PH3, H743.PG9, H743.PG14]),
                    Profile = W25qxx.W25Q256JV,
                },

                // Stage 20/30: On-chip hardware CRC, TRNG, watchdogs (IWDG + WWDG), LSE-backed RTC, and Bank 2 DTB Flash.
                new Crc("crc0", H743.CRC),
                new Rng("rng0", H743.RNG),
                new Iwdg("iwdg0", H743.IWDG1) { FreezeOnDebug = true },
                new Wwdg("wwdg0", H743.WWDG1) { FreezeOnDebug = true, NvicPriority = 8 },
                new Rtc("rtc0", H743.RTC),
                InternalFlash.ForDtbPartition("dtb_flash", H743.FLASH),

                // Stage 20/30: PWM backlight (20 kHz TIM3_CH3 on PB0, idle LOW to prevent boot flash).
                new Tim("tim3", H743.TIM3) { PeriodNs = PwmFamily.FreqHz(20_000), Channels = [bl0] },

                // Stage 20/30: On-chip 12-bit dual buffered DAC1 (PA4/PA5) + 48 kHz TIM6_TRGO + DMA1.S4.
                tim6,
                new Dac("dac0", H743.DAC1)
                {
                    Channels = [DacChannelSpec.Buffered(H743.PA4), DacChannelSpec.Buffered(H743.PA5)],
                    Trigger = DacTrigger.TimTrgo(tim6),
                    Dma = H743.DMA1.Stream4,
                },

                // Stage 30: Hardware timers: 32-bit Counter (TIM5), Quadrature Encoder x4 (TIM4 PB6/PB7), PWM Input Capture (TIM15 PE5).
                new Timer("timer0", H743.TIM5),
                new Timer("enc0", H743.TIM4, TimerMode.Encoder(
                    chA: H743.PB6, chB: H743.PB7,
                    scale: TimerEncoderScale.X4, filter: 4, pull: PinPull.Up)),
                new Timer("cap0", H743.TIM15, TimerMode.Capture(
                    TimChannel.Ch1, H743.PE5, TimerCaptureMode.PwmInput, tickHz: 1_000_000)),

                // Stage 20: Common-anode RGB LEDs (active-low), EXTI buttons (20 ms debounce), and CTP INT/RST.
                Gpio.Led("led0", H743.PA3.ActiveLow()),
                Gpio.Led("led1", H743.PB1.ActiveLow()),
                Gpio.Button("key0", H743.PA8.ActiveLow()),
                Gpio.Button("wkup", H743.PA2.ActiveLow()),
                tpInt,
                tpRst,

                // Stage 30: COM Type-C + U6 CH340X -> USART1 (115200 8N1, DMA1 S0/S1).
                new Uart("uart0", H743.USART1)
                {
                    Tx = H743.PA9, Rx = H743.PA10,
                    RxIo = Io.Dma(H743.DMA1.Stream0),
                    TxIo = Io.Dma(H743.DMA1.Stream1),
                },

                // Stage 30: 24-bit RGB888 LTDC on 40-pin LCD1 (LCD_RST NC on WKS70WSV078-WCT).
                new Ltdc("lcd0", H743.LTDC)
                {
                    Panel = RgbPanels.Wks70Wsv078Wct,
                    Pins = CoreV11Lcd1Pins,
                    Backlight = DisplayBacklight.Pwm(bl0),
                },

                // Stage 30: On-chip DMA2D (Chrom-ART v2) 2D raster accelerator.
                new Dma2d("gfx0", H743.DMA2D),

                // Stage 30: On-chip hardware JPEG codec (MDMA Ch0/Ch1 & 32 KB AXI ping-pong auto-derived).
                new Jpeg("jpeg0", H743.JPEG),

                // Stage 30/40: I2C2 (400 kHz, DMA1 S2/S3) -> Goodix GT9xx 5-point CTP; I2C4 (400 kHz, IRQ) -> EEPROM.
                new I2c("i2c2", H743.I2C2)
                {
                    Scl = H743.PB10, Sda = H743.PB11, SpeedHz = 400_000,
                    Transfer = Io.Dma(rx: H743.DMA1.Stream2, tx: H743.DMA1.Stream3),
                    Devices =
                    [
                        new Gt9xx("touch0")
                        {
                            Width = 1024, Height = 600,
                            IntPin = tpInt,
                            ResetPin = tpRst,
                        },
                    ],
                },
                new I2c("i2c4", H743.I2C4)
                {
                    Scl = H743.PD12, Sda = H743.PD13, SpeedHz = 400_000,
                    Devices =
                    [
                        new At24cxx("eeprom0") { Spec = At24cxxSpec.BL24C16F },
                    ],
                },

                // Stage 30: MicroSD card slot -> SDMMC1 4-bit IDMA (pure hardware; VFS bridge in Chosen).
                new Sdmmc("sd0", H743.SDMMC1)
                {
                    Ck = H743.PC12, Cmd = H743.PD2,
                    Data = [H743.PC8, H743.PC9, H743.PC10, H743.PC11],
                    Media = SdmmcMediaPolicy.SdOnly,
                },

                // Stage 30: Onboard 512 MB (4 Gb) SD NAND (U5 XCZSDNAND4GAS) -> SDMMC2 4-bit IDMA.
                new Sdmmc("sdnand0", H743.SDMMC2)
                {
                    Ck = H743.PC1, Cmd = H743.PA0,
                    Data = [H743.PB14, H743.PB15, H743.PB3, H743.PB4],
                    Media = SdmmcMediaPolicy.SdOnly,
                    Removable = false,
                },

                // Stage 30/40: USB2_OTG_FS composite device (CDC-ACM VCOM + CDC-NCM Ethernet).
                new UsbDev("usb0", H743.USB2_OTG_FS)
                {
                    Phy = UsbPhy.EmbeddedFs(dm: H743.PA11, dp: H743.PA12, transfer: Io.Dma()),
                    Identity = new(0x1209, 0x7430, 0x0101, "ICS Industrial", "ICS H743 Composite Device", "ICS-H743-000000"),
                    Functions =
                    [
                        new UsbSerial("usb_cdc0") { InterfaceName = "ICS Debug VCOM" },
                        new UsbNet("usb_net0") { InterfaceName = "ICS USB Ethernet (NCM)", MacAddress = "02:49:43:53:74:30" },
                    ],
                },
            ];
        }
    }

    public override Aliases Aliases =>
    [
        Alias.Required("debug", "uart0"),
        Alias.Optional("storage", "qspi0"),
        Alias.Optional("dtb", "dtb_flash"),
        Alias.Optional("eeprom", "eeprom0"),
        Alias.Optional("crc", "crc0"),
        Alias.Optional("rng", "rng0"),
        Alias.Optional("dac", "dac0"),
        Alias.Optional("timer", "timer0"),
        Alias.Optional("wdt", "iwdg0"),
        Alias.Optional("wwdt", "wwdg0"),
        Alias.Optional("rtc", "rtc0"),
        Alias.Optional("display", "lcd0"),
        Alias.Optional("gfx2d", "gfx0"),
        Alias.Optional("jpeg", "jpeg0"),
        Alias.Optional("touch", "touch0"),
        Alias.Optional("sdcard", "sd0"),
        Alias.Optional("sdnand", "sdnand0"),
        .. Alias.OptionalSelf("bl0", "enc0", "cap0", "led0", "led1", "key0", "wkup", "i2c2", "i2c4", "usb0", "usb_cdc0", "usb_net0"),
    ];

    public override Chosen Chosen => new()
    {
        Console = "uart0",
        Policies = [PosixVfs.Block("sd0"), PosixVfs.Block("sdnand0"), PosixClock.SyncFrom("rtc0")],
    };

    public override FirmwareDecl Firmware => new()
    {
        // Top 128 KB flash sector of STM32H743XI 2 MB Dual-Bank Flash (0x08000000..0x08200000).
        Dtb = DtbPartition.Flash(address: 0x081E0000, size: 128 * 1024),
    };
}
