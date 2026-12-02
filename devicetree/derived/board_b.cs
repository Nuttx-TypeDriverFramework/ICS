using CSConfig.Hardware;
using CSConfig.NuttX.Families;
using ST.STM32.STM32H7.Host;
using Winbond.Devices.W25qxx;
using static ICS.Boards.IcsStm32H723ZgBoard;

namespace ICS.Boards;

/// <summary>
/// Derived Board B sharing the exact single firmware image of IcsStm32H723ZgBoard:
/// 1. Swaps 'debug' (USART2) and 'modbus' (USART1) aliases (§8.2 Test 1).
/// 2. Adds SPI4 on V1.3 Header H1 (PE2 SCK, PE5 MISO, PE6 MOSI) with DMA1 S4/S5
///    and attaches a chip-neutral Winbond W25Qxx NOR flash on CS pin PE4 bound
///    to optional alias 'storage' (WP9).
/// </summary>
public sealed class IcsStm32H723ZgBoardB : DerivedBoard<IcsStm32H723ZgBoard>
{
    public override string Name => "ics-stm32h723zg-b";

    public override IEnumerable<IDeviceNode> Devices
    {
        get
        {
            var spi4 = Stm32H7Spi.Create(
                "spi4", H723, ClockPlan, H723.SPI4,
                sck: H723.PE2, miso: H723.PE5, mosi: H723.PE6,
                maxHz: 20_000_000,
                transport: TransportMode.Dma, rxDma: H723.DMA1.Stream4, txDma: H723.DMA1.Stream5);

            return
            [
                Stm32H7Uart.Create(
                    "uart0", H723, ClockPlan, H723.USART1, tx: H723.PA9, rx: H723.PA10,
                    line: UartFamily.Line(115200), rxMode: UartRx.Raw(),
                    txTransport: TransportMode.Dma, rxTransport: TransportMode.Dma,
                    rxDma: H723.DMA1.Stream0, txDma: H723.DMA1.Stream1),

                Stm32H7Uart.Create(
                    "uart1", H723, ClockPlan, H723.USART2, tx: H723.PD5, rx: H723.PA3,
                    line: UartFamily.Line(115200), rxMode: UartRx.Raw(),
                    txTransport: TransportMode.Dma, rxTransport: TransportMode.Dma,
                    rxDma: H723.DMA1.Stream2, txDma: H723.DMA1.Stream3),

                Base.Device("sd0"),

                spi4,

                W25qxx.Create("flash0", spi4, cs: H723.PE4, maxHz: 20_000_000)
            ];
        }
    }

    public override Aliases Aliases => new()
    {
        ["debug"] = "uart1",
        ["modbus"] = "uart0",
        ["sdcard"] = "sd0",
        ["storage"] = "flash0"
    };

    public override Chosen Chosen => new() { Console = "uart0" };
}
