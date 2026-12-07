using CSConfig.Hardware;
using CSConfig.NuttX.Families;
using ST.STM32.STM32H7.Host;
using Winbond.Devices.W25qxx;
using static ICS.Boards.IcsStm32H723ZgBoard;

namespace ICS.Boards;

/// <summary>
/// Derived Board B sharing the exact single firmware image of IcsStm32H723ZgBoard:
/// swaps 'debug' (USART2) and 'modbus' (USART1), adds SPI4 + nested W25Qxx ('storage'),
/// and omits RTC so Chosen overrides Policies to [PosixVfs.Block("sd0")] only.
/// </summary>
public sealed class IcsStm32H723ZgBoardB : DerivedBoard<IcsStm32H723ZgBoard>
{
    public override string Name => "ics-stm32h723zg-b";

    public override IEnumerable<IDeviceNode> Devices =>
    [
        Base.Device("uart0"),
        Base.Device("uart1"),
        Base.Device("sd0"),
        new Spi("spi4", H723.SPI4)
        {
            Sck = H723.PE2, Miso = H723.PE5, Mosi = H723.PE6,
            Transfer = Io.Dma(rx: H723.DMA1.Stream4, tx: H723.DMA1.Stream5),
            Devices = [new W25qxx("flash0") { Cs = H723.PE4.ActiveLow() }],
        },
    ];

    public override Aliases Aliases =>
    [
        Alias.Bind("debug", "uart1"),
        Alias.Bind("modbus", "uart0"),
        Alias.Bind("sdcard", "sd0"),
        Alias.Bind("storage", "flash0"),
    ];

    public override Chosen Chosen => new() { Console = "uart0", Policies = [PosixVfs.Block("sd0")] };
}
