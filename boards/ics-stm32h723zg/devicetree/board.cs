using CSConfig.Hardware;
using CSConfig.NuttX.Families;
using CSConfig.NuttX.Families.Usb;
using Memory.Devices.W25qxx;
using Network.Devices.Yt8512h;
using ST.STM32.STM32H7;
using ST.STM32.STM32H7.Host;
using ST.STM32.STM32H7.STM32H723;
using Timer = ST.STM32.STM32H7.Host.Timer;

namespace ICS.Boards;

public sealed class IcsStm32H723ZgBoard : BoardDefinition
{
    internal static readonly PartSelection H723 = STM32H723ZGT6.Chip;

    public override string Name => "ics-stm32h723zg";
    public override IChip Chip => H723;

    // 8 MHz HSE -> 550 MHz SYSCLK, 275 MHz HCLK, 137.5 MHz APB1/2/3/4; HSI48 + CRS for USB.
    public override IClockPlan Clock { get; } = new H723ClockPlan
    {
        HseCrystalHz = 8_000_000,
        Pll1Source = Pll1ClockSource.HseCrystal,
        Pll1M = 4, Pll1N = 275, Pll1P = 1,
        Pll2M = 4, Pll2N = 200, Pll2P = 8, Pll2Q = 5, Pll2R = 2,
        SdmmcSource = SdmmcClockSource.Pll2R,
        AdcSource = AdcClockSource.Pll2P,
        FdcanSource = FdcanClockSource.Pll2Q,
        FmcSource = FmcClockSource.D1Hclk,
        OspiSource = OspiClockSource.Pll2R,
        I2c1235Source = I2c1235ClockSource.Hsi,
        UsbSource = UsbClockSource.Hsi48,
        SystemSource = SystemClockSource.Pll1P,
        CpuDivider = 1, AhbDivider = 2,
        Apb1Divider = 2, Apb2Divider = 2, Apb3Divider = 2, Apb4Divider = 2,
    };

    public override IEnumerable<IDeviceNode> Devices
    {
        get
        {
            var phyRst = Gpio.Reset("phy_rst", H723.PF10.ActiveLow());
            var tim6 = Tim.Trigger("tim6", H723.TIM6, sampleHz: 20_000);
            var tim7 = Tim.Trigger("tim7", H723.TIM7, sampleHz: 50_000);
            var can0 = new Fdcan("can0", H723.FDCAN1)
            {
                Tx = H723.PB9, Rx = H723.PB8,
                BitRate = CanBitRate.FdBrs(500_000, dataBps: 2_000_000),
            };

            return
            [
                // U9 W9825G6KH-6I 32 MB 16-bit SDRAM on FMC Bank 1 @ 91.67 MHz (PC2_C/PC3_C analog-switch pads).
                new FmcSdram("sdram0", H723.FMC, FmcSdramBank.Bank1)
                {
                    Address =
                    [
                        H723.PF0,  H723.PF1,  H723.PF2,  H723.PF3,  H723.PF4,  H723.PF5,
                        H723.PF12, H723.PF13, H723.PF14, H723.PF15, H723.PG0,  H723.PG1, H723.PG2,
                    ],
                    BankAddress = [H723.PG4, H723.PG5],
                    Data =
                    [
                        H723.PD14, H723.PD15, H723.PD0,  H723.PD1,  H723.PE7,  H723.PE8,  H723.PE9,  H723.PE10,
                        H723.PA4,  H723.PA5,  H723.PE13, H723.PE14, H723.PE15, H723.PD8,  H723.PD9,  H723.PD10,
                    ],
                    ByteMasks = [H723.PE0, H723.PE1],
                    Sdclk = H723.PG8, Sdcke = H723.PC3_C, Sdne = H723.PC2_C,
                    Sdnras = H723.PF11, Sdncas = H723.PG15, Sdnwe = H723.PC0,
                    ColumnBits = 9,
                    Timing = new(LoadToActive: 2, ExitSelfRefresh: 8, SelfRefresh: 5,
                        RowCycle: 7, WriteRecovery: 3, RpDelay: 2, RcdDelay: 2),
                    SdClockDivider = 3, CasLatency = 3, ReadPipeDelay = 1,
                    AllowExecute = true,
                },

                // U13 W25Q512JVEIQ 64 MB Quad-SPI NOR Flash @ 100 MHz.
                new OspiFlash("ospi0", H723.OCTOSPI1)
                {
                    Ncs = H723.PG6, Clk = H723.PB2,
                    Data = [H723.PF8, H723.PF9, H723.PF7, H723.PF6],
                    Profile = W25qxx.W25Q512JV,
                },

                new Dma2d("gfx0", H723.DMA2D),
                new Crc("crc0", H723.CRC),
                new Rng("rng0", H723.RNG),
                new Iwdg("iwdg0", H723.IWDG1) { FreezeOnDebug = true },
                new Wwdg("wwdg0", H723.WWDG1) { FreezeOnDebug = true, NvicPriority = 8 },
                new Rtc("rtc0", H723.RTC),

                // CN1 J-Link VCOM (USART1) & Header H3 auxiliary UART (USART2).
                new Uart("uart0", H723.USART1)
                {
                    Tx = H723.PA9, Rx = H723.PA10,
                    RxIo = Io.Dma(H723.DMA1.Stream0), TxIo = Io.Dma(H723.DMA1.Stream1),
                },
                new Uart("uart1", H723.USART2)
                {
                    Tx = H723.PD5, Rx = H723.PA3,
                    RxIo = Io.Dma(H723.DMA1.Stream2), TxIo = Io.Dma(H723.DMA1.Stream3),
                },

                // CARD1 microSD slot -> SDMMC2 4-bit IDMA (pure hardware; /dev/sd0 bridged in Chosen).
                new Sdmmc("sd0", H723.SDMMC2)
                {
                    Ck = H723.PD6, Cmd = H723.PA0,
                    Data = [H723.PB14, H723.PB15, H723.PG11, H723.PG12],
                    CardDetect = H723.PD12.ActiveLow(),
                    Media = SdmmcMediaPolicy.SdOnly,
                },

                // 4-in-1 USB 2.0 Composite Device (nested Functions; explicit ICS vendor/product strings).
                new UsbDev("usb0", H723.USB1_OTG_HS)
                {
                    Phy = UsbPhy.EmbeddedFs(dm: H723.PA11, dp: H723.PA12, transfer: Io.Dma()),
                    Identity = new(0x1209, 0x7230, 0x0101, "ICS Industrial", "ICS H723 Composite Device", "ICS-H723-000000"),
                    Functions =
                    [
                        new UsbSerial("usb_cdc0") { InterfaceName = "ICS Debug VCOM" },
                        new UsbBulk("usb_bulk0")
                        {
                            InterfaceName = "ICS HighSpeed Bulk",
                            WinUsbInterfaceGuid = "{7B8F4C10-5E21-4A92-9D17-8B3F2201C723}",
                        },
                        new UsbNet("usb_net0") { InterfaceName = "ICS USB Ethernet (NCM)", MacAddress = "02:49:43:53:72:30" },
                        new UsbMsc("usb_msc0")
                        {
                            InterfaceName = "ICS Card Reader",
                            VendorStr = "ICS     ", ProductStr = "SD Card Reader  ",
                            IoBufSectors = 64,
                        },
                    ],
                },

                // Board LEDs (active-high), button (SW2 EXTI2), ETH PHY reset, and H1 loopback pair.
                Gpio.Led("led0", H723.PE3.ActiveHigh()),
                Gpio.Led("led1", H723.PE4.ActiveHigh()),
                Gpio.Led("led2", H723.PE5.ActiveHigh()),
                Gpio.Button("key0", H723.PE2.ActiveLow()),
                phyRst,
                new Gpio("gpio_out0", H723.PE6.ActiveHigh(), GpioMode.Output()),
                new Gpio("gpio_in0",  H723.PE11.ActiveHigh(), GpioMode.Input(GpioPull.Down, irq: new())),

                // U7 YT8512H 100M RMII Ethernet MAC + nested chip-independent PHY.
                new Eth("eth0", H723.ETH)
                {
                    Mdc = H723.PC1, Mdio = H723.PA2, RefClk = H723.PA1, CrsDv = H723.PA7,
                    Rxd0 = H723.PC4, Rxd1 = H723.PC5, TxEn = H723.PB11, Txd0 = H723.PG13, Txd1 = H723.PG14,
                    Phy = new Yt8512h("phy0") { PhyAddress = 1, ResetPin = phyRst },
                },

                // Header H1.9 / H4.4 -> I2C3 @ 400 kHz + DMA1 S4/S5.
                new I2c("i2c3", H723.I2C3)
                {
                    Scl = H723.PA8, Sda = H723.PC9, SpeedHz = 400_000,
                    Transfer = Io.Dma(rx: H723.DMA1.Stream4, tx: H723.DMA1.Stream5),
                },

                // Shared fixed 20 kHz TIM3 & exclusive mutable 1 kHz TIM4 PWM hosts.
                new Tim("tim3", H723.TIM3)
                {
                    PeriodNs = PwmFamily.FreqHz(20_000),
                    Channels = [new Pwm("pwm0", TimChannel.Ch1, H723.PC6), new Pwm("pwm1", TimChannel.Ch2, H723.PC7)],
                },
                new Tim("tim4", H723.TIM4)
                {
                    PeriodNs = PwmFamily.FreqHz(1_000),
                    PeriodPolicy = PwmPeriodPolicy.Mutable,
                    Channels = [new Pwm("pwm2", TimChannel.Ch2, H723.PD13)],
                },

                // ADC3 (D3 domain, BDMA CH0) internal diagnostic channels.
                new Adc("adc3", H723.ADC3)
                {
                    Transfer = Io.Dma(H723.BDMA.Channel0),
                    Channels =
                    [
                        AdcChannel.Internal("ain_vrefint",   AdcInternalInput.VrefInt,    minSampleNs: 5_000),
                        AdcChannel.Internal("ain_chip_temp", AdcInternalInput.TempSensor, minSampleNs: 10_000),
                        AdcChannel.Internal("ain_vbat_div4", AdcInternalInput.VbatDiv4,   minSampleNs: 10_000),
                    ],
                },

                // ADC1 16-bit 20 kHz TIM6_TRGO + DMA1.S6 circular stream.
                tim6,
                new AdcStream("adc1_wave", H723.ADC1)
                {
                    Resolution = AdcResolution.Bits16,
                    Trigger = AdcTrigger.TimTrgo(tim6),
                    Dma = H723.DMA1.Stream6,
                    RingFrames = 256,
                    Channels = [AdcChannelSpec.SingleEnded(H723.PA6), AdcChannelSpec.SingleEnded(H723.PB1)],
                },

                // On-chip 12-bit internal-only DAC1 (protects PA4/PA5 FMC SDRAM D8/D9) + 50 kHz TIM7_TRGO + DMA1.S7.
                tim7,
                new Dac("dac0", H723.DAC1)
                {
                    Channels = [DacChannelSpec.InternalOnly(1), DacChannelSpec.InternalOnly(2)],
                    Trigger = DacTrigger.TimTrgo(tim7),
                    Dma = H723.DMA1.Stream7,
                },

                // Hardware timers: 32-bit Counter (TIM5) and PWM Input Capture (TIM15 PC12).
                new Timer("timer0", H723.TIM5),
                new Timer("cap0", H723.TIM15, TimerMode.Capture(
                    TimChannel.Ch1, H723.PC12, TimerCaptureMode.PwmInput, tickHz: 1_000_000)),

                // Dual CAN-FD transceivers sharing 10 KB Message RAM (can1 cloned via record 'with').
                can0,
                can0 with { Name = "can1", Instance = H723.FDCAN2, Tx = H723.PB13, Rx = H723.PB12 },
            ];
        }
    }

    public override Aliases Aliases =>
    [
        Alias.Required("debug", "uart0"),
        Alias.Required("modbus", "uart1"),
        Alias.Required("sdcard", "sd0"),
        Alias.Optional("vrefint", "ain_vrefint"),
        Alias.Optional("chip_temp", "ain_chip_temp"),
        Alias.Optional("vbat_div4", "ain_vbat_div4"),
        Alias.Optional("wave_in", "adc1_wave"),
        Alias.Optional("gfx2d", "gfx0"),
        Alias.Optional("crc", "crc0"),
        Alias.Optional("rng", "rng0"),
        Alias.Optional("dac", "dac0"),
        Alias.Optional("timer", "timer0"),
        Alias.Optional("wdt", "iwdg0"),
        Alias.Optional("wwdt", "wwdg0"),
        Alias.Optional("rtc", "rtc0"),
        .. Alias.OptionalSelf(
            "usb0", "usb_cdc0", "usb_bulk0", "usb_net0", "usb_msc0",
            "led0", "led1", "led2", "key0", "phy_rst", "gpio_out0", "gpio_in0",
            "i2c3", "pwm0", "pwm1", "pwm2", "cap0", "can0", "can1", "eth0", "ospi0"),
    ];

    public override Chosen Chosen => new() { Console = "uart0", Policies = [PosixVfs.Block("sd0"), PosixClock.SyncFrom("rtc0")] };

    public override FirmwareDecl Firmware => new()
    {
        Dtb = DtbPartition.Flash(address: 0x080E0000, size: 64 * 1024),
        AlsoSupport =
        [
            Spi.Support(maxDevices: 1, transport: TransportMode.Dma),
            W25qxx.Support(maxDevices: 1),
        ],
        Capacity =
        [
            UsbSerialFamily.Max(devices: 1, storageBytes: 3072),
            UsbMscFamily.Max(devices: 1, storageBytes: 33280),
        ],
        OptionalAliases = [("storage", MtdFamily.Ref)],
    };
}
