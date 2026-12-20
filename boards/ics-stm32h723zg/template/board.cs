// Template originated from: ICS.stm32h723zg @ 1.0.0
// Copy this directory anywhere to start an independent customer firmware project.
// Only modules instantiated with `new` in Devices / Modules are compiled into firmware (D26).

using CSConfig.Hardware;
using CSConfig.NuttX;
using CSConfig.NuttX.Families;
using CSConfig.NuttX.Families.Usb;
using Memory.Devices.W25qxx;
using Network.Devices.Yt8512h;
using ST.STM32.STM32H7;
using ST.STM32.STM32H7.Host;
using ST.STM32.STM32H7.STM32H723;
using Timer = ST.STM32.STM32H7.Host.Timer;

namespace MyProduct;

public sealed class MyProductBoard : BoardDefinition
{
    private readonly PartSelection mcu;
    private readonly H723ClockPlan clock;
    private readonly IDeviceNode[] devices;
    private readonly IModuleNode[] modules;

    public MyProductBoard()
    {
        mcu = STM32H723ZGT6.Chip;

        // 8 MHz HSE -> 550 MHz SYSCLK, 275 MHz HCLK, 137.5 MHz APB1/2/3/4; HSI48 + CRS for USB.
        clock = new H723ClockPlan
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

        var phyRst = Gpio.Reset("phy_rst", mcu.PF10.ActiveLow());
        var tim6 = Tim.Trigger("tim6", mcu.TIM6, sampleHz: 20_000);
        var tim7 = Tim.Trigger("tim7", mcu.TIM7, sampleHz: 50_000);
        var can0 = new Fdcan("can0", mcu.FDCAN1)
        {
            Tx = mcu.PB9, Rx = mcu.PB8,
            BitRate = CanBitRate.FdBrs(500_000, dataBps: 2_000_000),
        };

        var kernel = new NuttXKernel(mcu);
        var apps   = new NuttXApps(kernel);

        devices =
        [
            // U9 W9825G6KH-6I 32 MB 16-bit SDRAM on FMC Bank 1 @ 91.67 MHz.
            new FmcSdram("sdram0", mcu.FMC, FmcSdramBank.Bank1)
            {
                Address =
                [
                    mcu.PF0,  mcu.PF1,  mcu.PF2,  mcu.PF3,  mcu.PF4,  mcu.PF5,
                    mcu.PF12, mcu.PF13, mcu.PF14, mcu.PF15, mcu.PG0,  mcu.PG1, mcu.PG2,
                ],
                BankAddress = [mcu.PG4, mcu.PG5],
                Data =
                [
                    mcu.PD14, mcu.PD15, mcu.PD0,  mcu.PD1,  mcu.PE7,  mcu.PE8,  mcu.PE9,  mcu.PE10,
                    mcu.PA4,  mcu.PA5,  mcu.PE13, mcu.PE14, mcu.PE15, mcu.PD8,  mcu.PD9,  mcu.PD10,
                ],
                ByteMasks = [mcu.PE0, mcu.PE1],
                Sdclk = mcu.PG8, Sdcke = mcu.PC3_C, Sdne = mcu.PC2_C,
                Sdnras = mcu.PF11, Sdncas = mcu.PG15, Sdnwe = mcu.PC0,
                ColumnBits = 9,
                Timing = new(LoadToActive: 2, ExitSelfRefresh: 8, SelfRefresh: 5,
                    RowCycle: 7, WriteRecovery: 3, RpDelay: 2, RcdDelay: 2),
                SdClockDivider = 3, CasLatency = 3, ReadPipeDelay = 1,
                AllowExecute = true,
            },

            // U13 W25Q512JVEIQ 64 MB Quad-SPI NOR Flash @ 100 MHz.
            new OspiFlash("ospi0", mcu.OCTOSPI1)
            {
                Ncs = mcu.PG6, Clk = mcu.PB2,
                Data = [mcu.PF8, mcu.PF9, mcu.PF7, mcu.PF6],
                Profile = W25qxx.W25Q512JV,
            },

            new Dma2d("gfx0", mcu.DMA2D),
            new Crc("crc0", mcu.CRC),
            new Rng("rng0", mcu.RNG),
            new Iwdg("iwdg0", mcu.IWDG1) { FreezeOnDebug = true },
            new Wwdg("wwdg0", mcu.WWDG1) { FreezeOnDebug = true, NvicPriority = 8 },
            new Rtc("rtc0", mcu.RTC),

            // CN1 J-Link VCOM (USART1) & Header H3 auxiliary UART (USART2).
            new Uart("uart0", mcu.USART1)
            {
                Tx = mcu.PA9, Rx = mcu.PA10,
                RxIo = Io.Dma(mcu.DMA1.Stream0), TxIo = Io.Dma(mcu.DMA1.Stream1),
            },
            new Uart("uart1", mcu.USART2)
            {
                Tx = mcu.PD5, Rx = mcu.PA3,
                RxIo = Io.Dma(mcu.DMA1.Stream2), TxIo = Io.Dma(mcu.DMA1.Stream3),
            },

            // CARD1 microSD slot -> SDMMC2 4-bit IDMA.
            new Sdmmc("sd0", mcu.SDMMC2)
            {
                Ck = mcu.PD6, Cmd = mcu.PA0,
                Data = [mcu.PB14, mcu.PB15, mcu.PG11, mcu.PG12],
                CardDetect = mcu.PD12.ActiveLow(),
                Media = SdmmcMediaPolicy.SdOnly,
            },

            // 4-in-1 USB 2.0 Composite Device.
            new UsbDev("usb0", mcu.USB1_OTG_HS)
            {
                Phy = UsbPhy.EmbeddedFs(dm: mcu.PA11, dp: mcu.PA12, transfer: Io.Dma()),
                Identity = new(0x1209, 0x7230, 0x0101, "ICS Industrial", "MyProduct H723 Device", "MYPROD-000001"),
                Functions =
                [
                    new UsbSerial("usb_cdc0") { InterfaceName = "Debug VCOM" },
                    new UsbBulk("usb_bulk0")
                    {
                        InterfaceName = "HighSpeed Bulk",
                        WinUsbInterfaceGuid = "{7B8F4C10-5E21-4A92-9D17-8B3F2201C723}",
                    },
                    new UsbNet("usb_net0") { InterfaceName = "USB Ethernet (NCM)", MacAddress = "02:49:43:53:72:30" },
                    new UsbMsc("usb_msc0")
                    {
                        InterfaceName = "Card Reader",
                        VendorStr = "ICS     ", ProductStr = "SD Card Reader  ",
                        IoBufSectors = 64,
                    },
                ],
            },

            // Board LEDs, button, ETH PHY reset, and H1 loopback pair.
            Gpio.Led("led0", mcu.PE3.ActiveHigh()),
            Gpio.Led("led1", mcu.PE4.ActiveHigh()),
            Gpio.Led("led2", mcu.PE5.ActiveHigh()),
            Gpio.Button("key0", mcu.PE2.ActiveLow()),
            phyRst,
            new Gpio("gpio_out0", mcu.PE6.ActiveHigh(), GpioMode.Output()),
            new Gpio("gpio_in0",  mcu.PE11.ActiveHigh(), GpioMode.Input(GpioPull.Down, irq: new())),

            // U7 YT8512H 100M RMII Ethernet MAC + nested chip-independent PHY.
            new Eth("eth0", mcu.ETH)
            {
                Mdc = mcu.PC1, Mdio = mcu.PA2, RefClk = mcu.PA1, CrsDv = mcu.PA7,
                Rxd0 = mcu.PC4, Rxd1 = mcu.PC5, TxEn = mcu.PB11, Txd0 = mcu.PG13, Txd1 = mcu.PG14,
                Phy = new Yt8512h("phy0") { PhyAddress = 1, ResetPin = phyRst },
            },

            // Header H1.9 / H4.4 -> I2C3 @ 400 kHz + DMA1 S4/S5.
            new I2c("i2c3", mcu.I2C3)
            {
                Scl = mcu.PA8, Sda = mcu.PC9, SpeedHz = 400_000,
                Transfer = Io.Dma(rx: mcu.DMA1.Stream4, tx: mcu.DMA1.Stream5),
            },

            // Shared fixed 20 kHz TIM3 & exclusive mutable 1 kHz TIM4 PWM hosts.
            new Tim("tim3", mcu.TIM3)
            {
                PeriodNs = PwmFamily.FreqHz(20_000),
                Channels = [new Pwm("pwm0", TimChannel.Ch1, mcu.PC6), new Pwm("pwm1", TimChannel.Ch2, mcu.PC7)],
            },
            new Tim("tim4", mcu.TIM4)
            {
                PeriodNs = PwmFamily.FreqHz(1_000),
                PeriodPolicy = PwmPeriodPolicy.Mutable,
                Channels = [new Pwm("pwm2", TimChannel.Ch2, mcu.PD13)],
            },

            // ADC3 internal diagnostic channels.
            new Adc("adc3", mcu.ADC3)
            {
                Transfer = Io.Dma(mcu.BDMA.Channel0),
                Channels =
                [
                    AdcChannel.Internal("ain_vrefint",   AdcInternalInput.VrefInt,    minSampleNs: 5_000),
                    AdcChannel.Internal("ain_chip_temp", AdcInternalInput.TempSensor, minSampleNs: 10_000),
                    AdcChannel.Internal("ain_vbat_div4", AdcInternalInput.VbatDiv4,   minSampleNs: 10_000),
                ],
            },

            // ADC1 16-bit 20 kHz TIM6_TRGO + DMA1.S6 circular stream.
            tim6,
            new AdcStream("adc1_wave", mcu.ADC1)
            {
                Resolution = AdcResolution.Bits16,
                Trigger = AdcTrigger.TimTrgo(tim6),
                Dma = mcu.DMA1.Stream6,
                RingFrames = 256,
                Channels = [AdcChannelSpec.SingleEnded(mcu.PA6), AdcChannelSpec.SingleEnded(mcu.PB1)],
            },

            // On-chip 12-bit internal-only DAC1 + 50 kHz TIM7_TRGO + DMA1.S7.
            tim7,
            new Dac("dac0", mcu.DAC1)
            {
                Channels = [DacChannelSpec.InternalOnly(1), DacChannelSpec.InternalOnly(2)],
                Trigger = DacTrigger.TimTrgo(tim7),
                Dma = mcu.DMA1.Stream7,
            },

            // Hardware timers: 32-bit Counter (TIM5) and PWM Input Capture (TIM15 PC12).
            new Timer("timer0", mcu.TIM5),
            new Timer("cap0", mcu.TIM15, TimerMode.Capture(
                TimChannel.Ch1, mcu.PC12, TimerCaptureMode.PwmInput, tickHz: 1_000_000)),

            // Dual CAN-FD transceivers sharing 10 KB Message RAM.
            can0,
            can0 with { Name = "can1", Instance = mcu.FDCAN2, Tx = mcu.PB13, Rx = mcu.PB12 },
        ];

        modules = [kernel, apps];
    }

    public override string Name => "my-product-h723";
    public override IChip Chip => mcu;
    public override IClockPlan Clock => clock;
    public override IEnumerable<IDeviceNode> Devices => devices;
    public override IEnumerable<IModuleNode> Modules => modules;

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

    public override Chosen Chosen => new()
    {
        Console = "uart0",
        Policies = [PosixVfs.Block("sd0"), PosixClock.SyncFrom("rtc0")],
    };

    public override FirmwareDecl Firmware => new()
    {
        Dtb = DtbPartition.Flash(address: 0x080E0000, size: 64 * 1024),
        AlsoSupport =
        [
            Spi.Support(transport: TransportMode.Dma),
            W25qxx.Support(),
        ],
        OptionalAliases = [("storage", MtdFamily.Ref)],
    };
}
