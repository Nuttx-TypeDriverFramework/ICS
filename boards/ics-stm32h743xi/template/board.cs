// Template originated from: ICS.stm32h743xi @ 1.0.0
// Copy this directory anywhere to start an independent customer firmware project.
// Only modules instantiated with `new` in Devices / Modules are compiled into firmware (D26).

using CSConfig.Hardware;
using CSConfig.NuttX;
using CSConfig.NuttX.Families;
using CSConfig.NuttX.Families.Usb;
using LVGL;
using Memory.Devices.At24cxx;
using Memory.Devices.W25qxx;
using Panels.Devices.Gt9xx;
using Panels.Presets;
using ST.STM32.STM32H7;
using ST.STM32.STM32H7.Host;
using ST.STM32.STM32H7.STM32H743;
using Timer = ST.STM32.STM32H7.Host.Timer;

namespace MyProduct;

public sealed class MyProductBoard : BoardDefinition
{
    private readonly PartSelection mcu;
    private readonly H743ClockPlan clock;
    private readonly IDeviceNode[] devices;
    private readonly IModuleNode[] modules;

    public MyProductBoard()
    {
        mcu = STM32H743XIH6.Chip;

        // 25 MHz HSE -> 480 MHz SYSCLK (VOS0, LdoOnly), 240 MHz HCLK, 120 MHz APB1/2/3/4.
        // PLL2R = 200 MHz -> 100.0 MHz FMC SDCLK & 200 MHz SDMMC kernel clock.
        clock = new H743ClockPlan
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

        var bl0   = new Pwm("bl0", TimChannel.Ch3, mcu.PB0);
        var tim6  = Tim.Trigger("tim6", mcu.TIM6, sampleHz: 48_000);
        var tpInt = new Gpio("tp_int", mcu.PB5.ActiveLow(), GpioMode.Input(GpioPull.Up, irq: new()));
        var tpRst = Gpio.Reset("tp_rst", mcu.PB12.ActiveLow());

        var lcd0 = new Ltdc("lcd0", mcu.LTDC)
        {
            Panel = RgbPanels.Wks70Wsv078Wct,
            Pins = new LtdcPins
            {
                Red   = [mcu.PI15, mcu.PJ0,  mcu.PJ1,  mcu.PJ2,  mcu.PJ3,  mcu.PJ4,  mcu.PJ5,  mcu.PJ6],
                Green = [mcu.PJ7,  mcu.PJ8,  mcu.PJ9,  mcu.PJ10, mcu.PJ11, mcu.PK0,  mcu.PK1,  mcu.PK2],
                Blue  = [mcu.PJ12, mcu.PJ13, mcu.PJ14, mcu.PJ15, mcu.PK3,  mcu.PK4,  mcu.PK5,  mcu.PK6],
                Pclk = mcu.PI14, Hsync = mcu.PI12, Vsync = mcu.PI13, Den = mcu.PK7,
            },
            Backlight = DisplayBacklight.Pwm(bl0),
        };

        var touch0 = new Gt9xx("touch0")
        {
            Width = 1024, Height = 600,
            IntPin = tpInt,
            ResetPin = tpRst,
        };

        var kernel = new NuttXKernel(mcu);
        var apps   = new NuttXApps(kernel);
        var lvgl   = new Lvgl(kernel, lcd0, touch0);

        devices =
        [
            new FmcSdram("sdram0", mcu.FMC, FmcSdramBank.Bank2)
            {
                Address =
                [
                    mcu.PF0,  mcu.PF1,  mcu.PF2,  mcu.PF3,  mcu.PF4,  mcu.PF5,
                    mcu.PF12, mcu.PF13, mcu.PF14, mcu.PF15, mcu.PG0,  mcu.PG1,
                ],
                BankAddress = [mcu.PG4, mcu.PG5],
                Data =
                [
                    mcu.PD14, mcu.PD15, mcu.PD0,  mcu.PD1,  mcu.PE7,  mcu.PE8,  mcu.PE9,  mcu.PE10,
                    mcu.PE11, mcu.PE12, mcu.PE13, mcu.PE14, mcu.PE15, mcu.PD8,  mcu.PD9,  mcu.PD10,
                    mcu.PH8,  mcu.PH9,  mcu.PH10, mcu.PH11, mcu.PH12, mcu.PH13, mcu.PH14, mcu.PH15,
                    mcu.PI0,  mcu.PI1,  mcu.PI2,  mcu.PI3,  mcu.PI6,  mcu.PI7,  mcu.PI9,  mcu.PI10,
                ],
                ByteMasks = [mcu.PE0, mcu.PE1, mcu.PI4, mcu.PI5],
                Sdclk = mcu.PG8, Sdcke = mcu.PH7, Sdne = mcu.PH6,
                Sdnras = mcu.PF11, Sdncas = mcu.PG15, Sdnwe = mcu.PC0,
                ColumnBits = 9,
                Timing = new(LoadToActive: 2, ExitSelfRefresh: 8, SelfRefresh: 5,
                    RowCycle: 7, WriteRecovery: 3, RpDelay: 2, RcdDelay: 2),
                ReadPipeDelay = 1,
                AllowExecute = true,
            },

            new QspiFlash("qspi0", mcu.QUADSPI)
            {
                Ncs = mcu.PG6, Clk = mcu.PF10,
                Wiring = QspiFlashWiring.DualFlash(
                    bank1: [mcu.PF8, mcu.PF9, mcu.PF7, mcu.PF6],
                    bank2: [mcu.PH2, mcu.PH3, mcu.PG9, mcu.PG14]),
                Profile = W25qxx.W25Q256JV,
            },

            new Crc("crc0", mcu.CRC),
            new Rng("rng0", mcu.RNG),
            new Iwdg("iwdg0", mcu.IWDG1) { FreezeOnDebug = true },
            new Wwdg("wwdg0", mcu.WWDG1) { FreezeOnDebug = true, NvicPriority = 8 },
            new Rtc("rtc0", mcu.RTC),
            InternalFlash.ForDtbPartition("dtb_flash", mcu.FLASH),

            new Tim("tim3", mcu.TIM3) { PeriodNs = PwmFamily.FreqHz(20_000), Channels = [bl0] },
            tim6,
            new Dac("dac0", mcu.DAC1)
            {
                Channels = [DacChannelSpec.Buffered(mcu.PA4), DacChannelSpec.Buffered(mcu.PA5)],
                Trigger = DacTrigger.TimTrgo(tim6),
                Dma = mcu.DMA1.Stream4,
            },

            new Timer("timer0", mcu.TIM5),
            new Timer("enc0", mcu.TIM4, TimerMode.Encoder(
                chA: mcu.PB6, chB: mcu.PB7,
                scale: TimerEncoderScale.X4, filter: 4, pull: PinPull.Up)),
            new Timer("cap0", mcu.TIM15, TimerMode.Capture(
                TimChannel.Ch1, mcu.PE5, TimerCaptureMode.PwmInput, tickHz: 1_000_000)),

            Gpio.Led("led0", mcu.PA3.ActiveLow()),
            Gpio.Led("led1", mcu.PB1.ActiveLow()),
            Gpio.Button("key0", mcu.PA8.ActiveLow()),
            Gpio.Button("wkup", mcu.PA2.ActiveLow()),
            tpInt,
            tpRst,

            new Uart("uart0", mcu.USART1)
            {
                Tx = mcu.PA9, Rx = mcu.PA10,
                RxIo = Io.Dma(mcu.DMA1.Stream0),
                TxIo = Io.Dma(mcu.DMA1.Stream1),
            },

            lcd0,
            new Dma2d("gfx0", mcu.DMA2D),
            new Jpeg("jpeg0", mcu.JPEG),

            new I2c("i2c2", mcu.I2C2)
            {
                Scl = mcu.PB10, Sda = mcu.PB11, SpeedHz = 400_000,
                Transfer = Io.Dma(rx: mcu.DMA1.Stream2, tx: mcu.DMA1.Stream3),
                Devices = [touch0],
            },
            new I2c("i2c4", mcu.I2C4)
            {
                Scl = mcu.PD12, Sda = mcu.PD13, SpeedHz = 400_000,
                Devices = [new At24cxx("eeprom0") { Spec = At24cxxSpec.BL24C16F }],
            },

            new Sdmmc("sd0", mcu.SDMMC1)
            {
                Ck = mcu.PC12, Cmd = mcu.PD2,
                Data = [mcu.PC8, mcu.PC9, mcu.PC10, mcu.PC11],
                Media = SdmmcMediaPolicy.SdOnly,
            },
            new Sdmmc("sdnand0", mcu.SDMMC2)
            {
                Ck = mcu.PC1, Cmd = mcu.PA0,
                Data = [mcu.PB14, mcu.PB15, mcu.PB3, mcu.PB4],
                Media = SdmmcMediaPolicy.SdOnly,
                Removable = false,
            },

            new UsbDev("usb0", mcu.USB2_OTG_FS)
            {
                Phy = UsbPhy.EmbeddedFs(dm: mcu.PA11, dp: mcu.PA12, transfer: Io.Dma()),
                Identity = new(0x1209, 0x7430, 0x0101, "ICS Industrial", "MyProduct H743 Device", "MYPROD-000001"),
                Functions =
                [
                    new UsbSerial("usb_cdc0") { InterfaceName = "Debug VCOM" },
                    new UsbNet("usb_net0") { InterfaceName = "USB Ethernet (NCM)", MacAddress = "02:49:43:53:74:30" },
                ],
            },
        ];

        modules = [kernel, apps, lvgl];
    }

    public override string Name => "my-product-h743";
    public override IChip Chip => mcu;
    public override IClockPlan Clock => clock;
    public override IEnumerable<IDeviceNode> Devices => devices;
    public override IEnumerable<IModuleNode> Modules => modules;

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
        Dtb = DtbPartition.Flash(address: 0x081E0000, size: 128 * 1024),
    };
}
