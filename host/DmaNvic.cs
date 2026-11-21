using System.Globalization;
using ST.STM32.STM32H7.STM32H723;

namespace ICS.H723.Host;

public readonly record struct UartDmaRoutes(Dma1Stream Rx, Dma1Stream Tx)
{
    internal void Validate()
    {
        if (!Enum.IsDefined(Rx) || !Enum.IsDefined(Tx) || Rx == Tx)
            throw new InvalidDataException("OSCFG_REFERENCE: USART1 RX and TX require distinct DMA1 streams 0..7");
    }

    internal void Emit(Action<string, string> macro, string uart)
    {
        foreach (var (direction, stream) in new[] { ("RX", Rx), ("TX", Tx) })
        {
            var prefix = "DT_ICS_H723_UART_" + direction + "_DMA_";
            var instance = "DMA1_" + stream;
            macro(prefix + "STREAM", instance);
            macro(prefix + "IRQN", instance + "_IRQn");
            macro(prefix + "REQUEST", "DMA_REQUEST_" + uart + "_" + direction);
        }
    }
}

public readonly record struct UartNvic(byte Usart1, byte RxDma, byte TxDma)
{
    internal void Validate()
    {
        // BASEPRI masks levels 8..15 when these NuttX handlers take their IRQ lock.
        if (Usart1 is < 8 or > 15 || RxDma is < 8 or > 15 || TxDma is < 8 or > 15)
            throw new InvalidDataException("OSCFG_REFERENCE: USART1 and DMA IRQs require NuttX normal priority levels 8..15");
    }

    internal void Emit(Action<string, string> macro, string uart)
    {
        const string prefix = "DT_ICS_H723_UART_";
        static string U(byte level) => level.ToString(CultureInfo.InvariantCulture) + "u";
        macro(prefix + "IRQN", uart + "_IRQn");
        macro(prefix + "IRQ_NUMBER", "ARMV7M_IRQ_NUMBER(" + prefix + "IRQN)");
        macro(prefix + "IRQ_LEVEL", U(Usart1));
        macro(prefix + "IRQ_PRIORITY", "(" + prefix + "IRQ_LEVEL << (8u - __NVIC_PRIO_BITS))");
        macro(prefix + "RX_DMA_IRQ_LEVEL", U(RxDma));
        macro(prefix + "TX_DMA_IRQ_LEVEL", U(TxDma));
    }
}
