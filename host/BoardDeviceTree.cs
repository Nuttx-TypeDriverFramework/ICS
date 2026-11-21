using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ST.STM32.STM32H7;
using ST.STM32.STM32H7.Hal;
using ST.STM32.STM32H7.STM32H723;

namespace ICS.H723.Host;

public enum UartTransport { Pio, Irq, Dma }
public enum UartPinPull { None, Up, Down }
public enum UartPinDrive { PushPull, OpenDrain }
public enum UartPinSpeed { Low = 0, Medium = 1, High = 2, VeryHigh = 3 }

public sealed class BoardUart
{
    public required Peripheral Instance { get; init; }
    public required ChipPin Tx { get; init; }
    public required ChipPin Rx { get; init; }
    public required UartPinPull PinPull { get; init; }
    public required UartPinDrive PinDrive { get; init; }
    public required UartPinSpeed PinSpeed { get; init; }
    public required string Path { get; init; }
    public required Usart1ClockSource KernelSource { get; init; }
    public required uint ExpectedKernelHz { get; init; }
    public required uint BaudRate { get; init; }
    public required UartTransport RxTransport { get; init; }
    public required UartTransport TxTransport { get; init; }
    public required uint RxRingBytes { get; init; }
    public required uint RxChunkBytes { get; init; }
    public required uint PacketSlots { get; init; }
    public required uint PacketBytes { get; init; }
    public required uint MetadataReceivers { get; init; }
    public required uint SessionSlots { get; init; }
    public required uint RequestSlots { get; init; }
    public required uint Subscribers { get; init; }
    public required uint CopyTxBytes { get; init; }
    public required uint DiagnosticReceipts { get; init; }
    public required uint RxEvents { get; init; }
    public required uint ResultBytesPerRequest { get; init; }
    public required uint DescriptorBytesPerRequest { get; init; }
}

public sealed class BoardDeviceTree
{
    public required PartSelection Chip { get; init; }
    public required H723ClockPlan Pll { get; init; }
    public required UartDmaRoutes Dma { get; init; }
    public required BoardUart Uart { get; init; }
    public required UartNvic Nvic { get; init; }


    private static readonly string[] ChipErrata = ["axi-sram-corruption"];

    private const ulong ProductId = 0x4943534800000001UL;
    private const ulong UartDeviceId = 0x4943534800000101UL;
    private const ulong UartProviderId = 0x4943534800000102UL;
    private const uint UartClockResourceId = 0x00723111u;
    private const uint UartPinResourceId = 0x00723103u;
    private const uint UartIrqResourceId = 0x00723105u;
    private const uint RxDmaResourceId = 0x00723161u;
    private const uint TxDmaResourceId = 0x00723162u;
    private const uint RxPathId = 0x00723171u;
    private const uint TxPathId = 0x00723172u;
    private const uint RxRouteId = 0x00723181u;
    private const uint TxRouteId = 0x00723182u;

    public static int Run(string[] args, BoardDeviceTree tree)
    {
        try
        {
            if (args.Length != 2 || args[0] != "--output" ||
                string.IsNullOrWhiteSpace(args[1]))
                throw new ArgumentException("usage: --output <directory>");
            ArgumentNullException.ThrowIfNull(tree);
            tree.Validate();
            var output = System.IO.Path.GetFullPath(args[1]);
            var headerDir = System.IO.Path.Combine(output, "generated", "typed");
            Directory.CreateDirectory(headerDir);
            File.WriteAllText(System.IO.Path.Combine(headerDir, "ics_h723_uart_selected.h"),
                tree.EmitHeader(), new UTF8Encoding(false));
            var hardware = new
            {
                formatVersion = 1,
                board = "ics-stm32h723zg",
                part = tree.Chip.Part[..^2],
                cpu = "cortex-m7",
                flashBytes = 1048576,
                peripherals = new[] { "dma1", "dma2", "syscfg", "gpio-f", "gpio-g", tree.Uart.Instance.Name.ToLowerInvariant() },
                errata = ChipErrata
            };
            var json = JsonSerializer.Serialize(hardware, new JsonSerializerOptions
            {
                WriteIndented = true,
                TypeInfoResolver = new DefaultJsonTypeInfoResolver()
            });
            File.WriteAllText(System.IO.Path.Combine(output, "hardware-facts.json"),
                json + "\n", new UTF8Encoding(false));
            return 0;
        }
        catch (Exception error) when (error is ArgumentException or InvalidDataException or
            IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(error.Message);
            return 3;
        }
    }

    private void Validate()
    {
        if (!ReferenceEquals(Chip, STM32H723ZGT6.Chip) ||
            Chip.Part != "STM32H723ZGT6" ||
            !ReferenceEquals(Uart.Instance, H723Common.USART1))
            throw new InvalidDataException("OSCFG_REFERENCE: this Board routes USART1 on H723ZG PA9/PA10");
        Pll.Validate();
        Dma.Validate();
        Nvic.Validate();
        if (Pll.HseCrystalHz != 8_000_000)
            throw new InvalidDataException("OSCFG_REFERENCE: this board is fitted with an 8 MHz HSE crystal");
        if (Uart.ExpectedKernelHz != Pll.UartKernelHz(Uart.KernelSource) ||
            Uart.BaudRate == 0 || (ulong)Uart.ExpectedKernelHz < 16UL * Uart.BaudRate ||
            (ulong)Uart.ExpectedKernelHz > 65535UL * Uart.BaudRate)
            throw new InvalidDataException("OSCFG_CLOCK: USART1 kernel frequency or baud divisor does not match the selected clocks");
        if (!Uart.Path.StartsWith("/dev/", StringComparison.Ordinal) || Uart.Path.Length <= 5 ||
            Uart.Path.Skip(5).Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '/' or '-' or '_')) ||
            !Enum.IsDefined(Uart.RxTransport) || !Enum.IsDefined(Uart.TxTransport))
            throw new InvalidDataException("OSCFG_REFERENCE: invalid UART path, baud or transport");
        if (Uart.RxChunkBytes == 0 || Uart.RxRingBytes == 0 || Uart.RxRingBytes % Uart.RxChunkBytes != 0 ||
            Uart.RxRingBytes / Uart.RxChunkBytes < 2 || Uart.RxChunkBytes % 32 != 0 || Uart.PacketSlots == 0 || Uart.PacketBytes == 0 ||
            Uart.MetadataReceivers == 0 || Uart.SessionSlots == 0 || Uart.RequestSlots == 0 ||
            Uart.Subscribers == 0 || Uart.CopyTxBytes == 0 || Uart.DiagnosticReceipts == 0 ||
            Uart.RxEvents == 0 || Uart.ResultBytesPerRequest == 0 || Uart.DescriptorBytesPerRequest == 0 ||
            (ulong)Uart.PacketSlots * Uart.PacketBytes > uint.MaxValue ||
            (ulong)Uart.PacketSlots * Uart.MetadataReceivers > uint.MaxValue)
            throw new InvalidDataException("OSCFG_BUDGET: invalid selected UART capacities");

        // Reuse the pinned ST bondout and HAL UART field validation before publishing C.
        Chip.ValidateUart(Uart.Instance, Uart.Tx, Uart.Rx, new UartInit
        {
            BaudRate = Uart.BaudRate,
            WordLength = UartWordLengthChoice.UART_WORDLENGTH_8B,
            StopBits = UartStopBitsChoice.UART_STOPBITS_1,
            Parity = UartParityChoice.UART_PARITY_NONE,
            Mode = UartModeChoice.UART_MODE_TX_RX,
            HwFlowCtl = UartHwFlowCtlChoice.UART_HWCONTROL_NONE,
            OverSampling = UartOverSamplingChoice.UART_OVERSAMPLING_16,
            OneBitSampling = UartOneBitSamplingChoice.UART_ONE_BIT_SAMPLE_DISABLE,
            ClockPrescaler = UartClockPrescalerChoice.UART_PRESCALER_DIV1
        });
    }

    private string EmitHeader()
    {
        var c = new StringBuilder("/* Generated by host/board.cs; selected ICS H723 UART product input. */\n")
            .Append("#ifndef DT_ICS_H723_UART_SELECTED_H\n#define DT_ICS_H723_UART_SELECTED_H\n")
            .Append("#ifndef __ASSEMBLY__\n#include <stdint.h>\n#endif\n\n");
        void Macro(string name, string value) => c.Append("#define ").Append(name).Append(' ')
            .Append(value).Append('\n');
        static string U(uint value) => value.ToString(CultureInfo.InvariantCulture) + "u";
        static string U64(ulong value) => "UINT64_C(0x" + value.ToString("x16", CultureInfo.InvariantCulture) + ")";
        static string Mode(UartTransport mode) => mode switch
        {
            UartTransport.Pio => "OS_TRANSPORT_MODE_PIO",
            UartTransport.Irq => "OS_TRANSPORT_MODE_IRQ",
            UartTransport.Dma => "OS_TRANSPORT_MODE_DMA",
            _ => throw new InvalidDataException("OSCFG_REFERENCE: unknown UART transport")
        };

        c.AppendLine("/* PLL, system clock and bus clocks */");
        var system = Pll.SystemSource == SystemClockSource.Pll1P ? "PLL1" : "HSI";
        Macro("DT_ICS_H723_HSE_HZ", U(Pll.HseCrystalHz));
        Macro("DT_ICS_H723_PLL1_SOURCE", Pll.Pll1Source == Pll1ClockSource.HseCrystal ? "LL_RCC_PLLSOURCE_HSE" : "LL_RCC_PLLSOURCE_HSI");
        Macro("DT_ICS_H723_PLL1_M", U(Pll.Pll1M));
        Macro("DT_ICS_H723_PLL1_N", U(Pll.Pll1N));
        Macro("DT_ICS_H723_PLL1_P", U(Pll.Pll1P));
        Macro("DT_ICS_H723_PLL1_INPUT_RANGE", "LL_RCC_PLLINPUTRANGE_2_4");
        Macro("DT_ICS_H723_SYSCLK_SOURCE", "LL_RCC_SYS_CLKSOURCE_" + system);
        Macro("DT_ICS_H723_SYSCLK_STATUS", "LL_RCC_SYS_CLKSOURCE_STATUS_" + system);
        Macro("DT_ICS_H723_CPU_PRESCALER", "LL_RCC_SYSCLK_DIV_" + Pll.CpuDivider);
        Macro("DT_ICS_H723_AHB_PRESCALER", "LL_RCC_AHB_DIV_" + Pll.AhbDivider);
        foreach (var (bus, divider) in new[] { ("APB1", Pll.Apb1Divider), ("APB2", Pll.Apb2Divider),
                                               ("APB3", Pll.Apb3Divider), ("APB4", Pll.Apb4Divider) })
        {
            Macro("DT_ICS_H723_" + bus + "_PRESCALER", "LL_RCC_" + bus + "_DIV_" + divider);
        }
        Macro("DT_ICS_H723_CPU_HZ", U(Pll.CpuHz));
        Macro("DT_ICS_H723_HCLK_HZ", U(Pll.HclkHz));
        Macro("DT_ICS_H723_USART1_CLOCK_SOURCE", Uart.KernelSource == Usart1ClockSource.Pclk2 ?
            "LL_RCC_USART16_CLKSOURCE_PCLK2" : "LL_RCC_USART16_CLKSOURCE_HSI");
        Macro("DT_ICS_H723_USART1_KERNEL_HZ", Uart.KernelSource == Usart1ClockSource.Pclk2
            ? "(DT_ICS_H723_HCLK_HZ / " + U(Pll.Apb2Divider) + ") /* " + Uart.ExpectedKernelHz + " Hz */"
            : U(H723ClockPlan.HsiHz));
        Macro("DT_ICS_H723_AXI_SRAM_WORKAROUND", ChipErrata.Contains("axi-sram-corruption") ? "1u" : "0u");
        c.AppendLine("\n/* USART peripheral selection */");
        Macro("DT_ICS_H723_UART_INSTANCE", Uart.Instance.Name);
        Macro("DT_ICS_H723_UART_FORCE_RESET", "__HAL_RCC_" + Uart.Instance.Name + "_FORCE_RESET");
        Macro("DT_ICS_H723_UART_RELEASE_RESET", "__HAL_RCC_" + Uart.Instance.Name + "_RELEASE_RESET");
        c.AppendLine("\n/* DMA routing */");
        Dma.Emit(Macro, Uart.Instance.Name);
        c.AppendLine("\n/* NVIC vectors and priorities */");
        Nvic.Emit(Macro, Uart.Instance.Name);
        c.AppendLine("\n/* Product, providers and UART resources */");
        Macro("DT_ICS_H723_PRODUCT_ID", U64(ProductId));
        Macro("DT_ICS_H723_PRODUCT_REVISION", "1u");
        Macro("DT_ICS_H723_CPU_COMPATIBLE", "\"arm,cortex-m7\"");
        Macro("DT_ICS_H723_CPU_CLOCK_PROVIDER_DEVICE_ID", "UINT64_C(1)");
        Macro("DT_ICS_H723_CPU_POWER_PROVIDER_DEVICE_ID", "UINT64_C(2)");
        Macro("DT_ICS_H723_CPU_MASTER_ID", "1u");
        Macro("DT_ICS_H723_CPU_CLOCK_PROVIDER_DESCRIPTOR_ID", "1u");
        Macro("DT_ICS_H723_CPU_POWER_PROVIDER_DESCRIPTOR_ID", "2u");
        Macro("DT_ICS_H723_UART_PROVIDER_DESCRIPTOR_ID", "3u");
        Macro("DT_ICS_H723_CPU_CLOCK_RESOURCE_ID", "0x00723012u");
        Macro("DT_ICS_H723_CPU_CLOCK_OUTPUT_ID", "DT_ICS_H723_CPU_CLOCK_RESOURCE_ID");
        Macro("DT_ICS_H723_CPU_POWER_RESOURCE_ID", "0x00723020u");
        Macro("DT_ICS_H723_CPU_CLOCK_PROVIDER_PATH", "\"/dev/provider/cpu-clock\"");
        Macro("DT_ICS_H723_CPU_POWER_PROVIDER_PATH", "\"/dev/provider/cpu-power\"");
        Macro("DT_ICS_H723_UART_PROVIDER_PATH", "\"/dev/provider/usart1\"");
        Macro("DT_ICS_H723_UART_DEVICE_ID", U64(UartDeviceId));
        Macro("DT_ICS_H723_UART_PROVIDER_DEVICE_ID", U64(UartProviderId));
        Macro("DT_ICS_H723_UART_DESCRIPTOR_ID", "4u");
        Macro("DT_ICS_H723_UART_PATH", "\"" + Uart.Path + "\"");
        Macro("DT_ICS_H723_UART_COMPATIBLE", "\"ics,stm32h723-usart1\"");
        Macro("DT_ICS_H723_UART_CLOCK_RESOURCE_ID", U(UartClockResourceId));
        Macro("DT_ICS_H723_UART_CLOCK_OUTPUT_ID", "DT_ICS_H723_UART_CLOCK_RESOURCE_ID");
        Macro("DT_ICS_H723_UART_PIN_RESOURCE_ID", U(UartPinResourceId));
        Macro("DT_ICS_H723_UART_IRQ_RESOURCE_ID", U(UartIrqResourceId));
        Macro("DT_ICS_H723_UART_RX_DMA_RESOURCE_ID", U(RxDmaResourceId));
        Macro("DT_ICS_H723_UART_TX_DMA_RESOURCE_ID", U(TxDmaResourceId));
        Macro("DT_ICS_H723_UART_RX_PATH_ID", U(RxPathId));
        Macro("DT_ICS_H723_UART_TX_PATH_ID", U(TxPathId));
        Macro("DT_ICS_H723_UART_RX_ROUTE_ID", U(RxRouteId));
        Macro("DT_ICS_H723_UART_TX_ROUTE_ID", U(TxRouteId));
        Macro("DT_ICS_H723_UART_RX_CHANNEL_ID", "1u");
        Macro("DT_ICS_H723_UART_TX_CHANNEL_ID", "2u");
        Macro("DT_ICS_H723_UART_DMA_MASTER_ID", "2u");
        Macro("DT_ICS_H723_UART_DMA_AXI_VIEW_ID", "8u");
        var af = Chip.UartAlternateFunction(Uart.Instance, Uart.Tx, Uart.Rx).ToString(CultureInfo.InvariantCulture);
        var (pull, halPull, llPull) = Uart.PinPull switch
        {
            UartPinPull.None => ("OS_PIN_PULL_NONE", "GPIO_NOPULL", "LL_GPIO_PULL_NO"),
            UartPinPull.Up => ("OS_PIN_PULL_UP", "GPIO_PULLUP", "LL_GPIO_PULL_UP"),
            UartPinPull.Down => ("OS_PIN_PULL_DOWN", "GPIO_PULLDOWN", "LL_GPIO_PULL_DOWN"),
            _ => throw new InvalidDataException("OSCFG_REFERENCE: invalid UART pin pull")
        };
        var (drive, halMode, llOutput) = Uart.PinDrive switch
        {
            UartPinDrive.PushPull => ("OS_PIN_DRIVE_PUSH_PULL", "GPIO_MODE_AF_PP", "LL_GPIO_OUTPUT_PUSHPULL"),
            UartPinDrive.OpenDrain => ("OS_PIN_DRIVE_OPEN_DRAIN", "GPIO_MODE_AF_OD", "LL_GPIO_OUTPUT_OPENDRAIN"),
            _ => throw new InvalidDataException("OSCFG_REFERENCE: invalid UART pin drive")
        };
        var speed = Uart.PinSpeed switch
        {
            UartPinSpeed.Low => "LOW",
            UartPinSpeed.Medium => "MEDIUM",
            UartPinSpeed.High => "HIGH",
            UartPinSpeed.VeryHigh => "VERY_HIGH",
            _ => throw new InvalidDataException("OSCFG_REFERENCE: invalid UART pin speed")
        };
        Macro("DT_ICS_H723_UART_PIN_FUNCTION_ID", af + "u");
        Macro("DT_ICS_H723_UART_PIN_PULL", pull);
        Macro("DT_ICS_H723_UART_PIN_DRIVE", drive);
        Macro("DT_ICS_H723_UART_PIN_SLEW_ID", U((uint)Uart.PinSpeed));
        Macro("DT_ICS_H723_UART_HAL_MODE", halMode);
        Macro("DT_ICS_H723_UART_HAL_PULL", halPull);
        Macro("DT_ICS_H723_UART_HAL_SPEED", "GPIO_SPEED_FREQ_" + speed);
        Macro("DT_ICS_H723_UART_HAL_AF", "GPIO_AF" + af + "_" + Uart.Instance.Name);
        Macro("DT_ICS_H723_UART_LL_MODE", "LL_GPIO_MODE_ALTERNATE");
        Macro("DT_ICS_H723_UART_LL_OUTPUT", llOutput);
        Macro("DT_ICS_H723_UART_LL_PULL", llPull);
        Macro("DT_ICS_H723_UART_LL_SPEED", "LL_GPIO_SPEED_FREQ_" + speed);
        Macro("DT_ICS_H723_UART_LL_AF", "LL_GPIO_AF_" + af);
        var port = Uart.Tx.Name[1];
        Macro("DT_ICS_H723_UART_GPIO_PORT", "GPIO" + port);
        Macro("DT_ICS_H723_UART_GPIO_CLOCK_MASK", "LL_AHB4_GRP1_PERIPH_GPIO" + port);
        Macro("DT_ICS_H723_UART_GPIO_CLOCK_ENABLE", "__HAL_RCC_GPIO" + port + "_CLK_ENABLE");
        Macro("DT_ICS_H723_UART_GPIO_CLOCK_ENABLED", "__HAL_RCC_GPIO" + port + "_IS_CLK_ENABLED");
        foreach (var (signal, pin) in new[] { ("TX", Uart.Tx), ("RX", Uart.Rx) })
        {
            var index = uint.Parse(pin.Name.AsSpan(2), CultureInfo.InvariantCulture);
            Macro("DT_ICS_H723_UART_" + signal + "_PIN_ID", U(index + 1));
            Macro("DT_ICS_H723_UART_" + signal + "_MASK", "GPIO_PIN_" + pin.Name[2..]);
        }
        Macro("DT_ICS_H723_UART_BAUDRATE", U(Uart.BaudRate));
        Macro("DT_ICS_H723_UART_DATA_BITS", "8u");
        Macro("DT_ICS_H723_UART_PARITY", "OS_UART_PARITY_NONE");
        Macro("DT_ICS_H723_UART_STOP_HALF_BITS", "2u");
        Macro("DT_ICS_H723_UART_FLOW", "OS_UART_FLOW_NONE");
        Macro("DT_ICS_H723_UART_RS485", "OS_UART_RS485_OFF");
        Macro("DT_ICS_H723_UART_RX_MODE", "OS_UART_RX_RAW_CHUNK");
        Macro("DT_ICS_H723_UART_RX_DELIMITER", "OS_UART_DELIMITER_NONE");
        Macro("DT_ICS_H723_UART_RX_TRANSPORT_MODE", Mode(Uart.RxTransport));
        Macro("DT_ICS_H723_UART_TX_TRANSPORT_MODE", Mode(Uart.TxTransport));
        Macro("DT_ICS_H723_UART_RX_TRANSPORT_PATH_ID", Uart.RxTransport == UartTransport.Dma ? U(RxPathId) : "0u");
        Macro("DT_ICS_H723_UART_TX_TRANSPORT_PATH_ID", Uart.TxTransport == UartTransport.Dma ? U(TxPathId) : "0u");
        Macro("DT_ICS_H723_UART_RX_ALLOW_BOUNCE", "0u");
        Macro("DT_ICS_H723_UART_TX_ALLOW_BOUNCE", "0u");
        Macro("DT_ICS_H723_UART_RX_RING_BYTES", U(Uart.RxRingBytes));
        Macro("DT_ICS_H723_UART_RX_CHUNK_BYTES", U(Uart.RxChunkBytes));
        Macro("DT_ICS_H723_UART_RX_CHUNK_SLOTS", U(Uart.RxRingBytes / Uart.RxChunkBytes));
        Macro("DT_ICS_H723_UART_RX_ALIGNMENT", "32u");
        Macro("DT_ICS_H723_UART_RX_PACKET_SLOTS", U(Uart.PacketSlots));
        Macro("DT_ICS_H723_UART_RX_PACKET_BYTES", U(Uart.PacketBytes));
        Macro("DT_ICS_H723_UART_METADATA_RECEIVERS", U(Uart.MetadataReceivers));
        Macro("DT_ICS_H723_UART_SESSION_SLOTS", U(Uart.SessionSlots));
        Macro("DT_ICS_H723_UART_REQUEST_SLOTS", U(Uart.RequestSlots));
        Macro("DT_ICS_H723_UART_SUBSCRIBERS", U(Uart.Subscribers));
        Macro("DT_ICS_H723_UART_COPY_TX_BYTES", U(Uart.CopyTxBytes));
        Macro("DT_ICS_H723_UART_DIAG_RECEIPTS", U(Uart.DiagnosticReceipts));
        Macro("DT_ICS_H723_UART_RX_EVENTS", U(Uart.RxEvents));
        Macro("DT_ICS_H723_UART_RESULT_BYTES_PER_REQUEST", U(Uart.ResultBytesPerRequest));
        Macro("DT_ICS_H723_UART_DESCRIPTOR_BYTES_PER_REQUEST", U(Uart.DescriptorBytesPerRequest));
        return c.Append("\n#endif\n").ToString();
    }
}
