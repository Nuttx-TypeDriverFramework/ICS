using Nuttx.DeviceTree;
using ST.STM32.STM32H7;
using ST.STM32.STM32H7.Host;
using ST.STM32.STM32H7.STM32H723;
using static ST.STM32.STM32H7.Host.UartDefaults;

namespace ICS.Boards;

public sealed class IcsStm32H723ZgBoard : IBoardDefinition
{
    public IPlatformHardware BuildHardware(BoardBuildContext context)
    {
        bool useDma = context.ConfigName == "typed-dma";
        var chip = STM32H723ZGT6.Chip;
        var transport = useDma ? UartTransport.Dma : UartTransport.Irq;

        // V1.3 schematic CN1 J-Link VCOM (Pin 17 TX / Pin 5 RX) & header H3.
        var primary = new BoardUart(transport)
        {
            Instance = chip.USART1, Tx = chip.PA9, Rx = chip.PA10,
            Path = "/dev/uart0", Line = Line(115200),
            RxIdleAfterOneFrame = true,
            RxAllowBounce = useDma, TxAllowBounce = useDma,
            Dma = new(Rx: chip.DMA1.Stream0, Tx: chip.DMA1.Stream1)
        };

        // V1.3 schematic header H3 auxiliary UART (USART2: PD5 TX / PA3 RX).
        var auxiliary = new BoardUart(transport)
        {
            Instance = chip.USART2, Tx = chip.PD5, Rx = chip.PA3,
            Path = "/dev/uart1", Line = Line(115200),
            RxIdleAfterOneFrame = true,
            RxAllowBounce = useDma, TxAllowBounce = useDma,
            Dma = new(Rx: chip.DMA1.Stream2, Tx: chip.DMA1.Stream3)
        };

        return new BoardDeviceTree
        {
            BoardName = "ics-stm32h723zg",
            BouncePool = useDma ? new(BlockBytes: 256, BlockCount: 8) : null,
            Chip = chip,
            Pll = new H723ClockPlan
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
            },
            Console = chip.USART1,
            Uarts = [primary, auxiliary]
        }.Build(context);
    }
}
