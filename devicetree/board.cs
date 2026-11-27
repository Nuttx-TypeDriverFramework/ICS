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

    public override IEnumerable<IDeviceNode> Devices =>
    [
        // V1.3 schematic CN1 J-Link VCOM (Pin 17 PA9 TX / Pin 5 PA10 RX) -> circular DMA1 S0/S1.
        Stm32H7Uart.Create(
            "uart0", H723, ClockPlan, H723.USART1, tx: H723.PA9, rx: H723.PA10,
            line: UartFamily.Line(115200), rxMode: UartRx.Raw(ringBytes: 4096),
            useDma: true, rxDma: H723.DMA1.Stream0, txDma: H723.DMA1.Stream1),

        // V1.3 schematic header H3 auxiliary UART (USART2: PD5 TX / PA3 RX) -> circular DMA1 S2/S3.
        Stm32H7Uart.Create(
            "uart1", H723, ClockPlan, H723.USART2, tx: H723.PD5, rx: H723.PA3,
            line: UartFamily.Line(115200), rxMode: UartRx.Raw(ringBytes: 4096),
            useDma: true, rxDma: H723.DMA1.Stream2, txDma: H723.DMA1.Stream3),
    ];

    public override Aliases Aliases => new()
    {
        ["debug"] = "uart0",
        ["modbus"] = "uart1"
    };

    public override Chosen Chosen => new() { Console = "uart0" };

    public override FirmwareDecl Firmware => new()
    {
        Dtb = DtbPartition.Flash(address: 0x080E0000, size: 16 * 1024),
        Baseline = "configs/nsh/defconfig",
        AlsoSupport =
        [
            Stm32H7Spi.Support(maxDevices: 1, useDma: true),
            W25qxx.Support(maxDevices: 1)
        ],
        OptionalAliases =
        [
            ("storage", MtdFamily.Ref)
        ]
    };
}
