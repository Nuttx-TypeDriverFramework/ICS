#:project ./IcsH723UartHost.csproj
#:property PublishAot=false
using ICS.H723.Host;
using ST.STM32.STM32H7.STM32H723;

return BoardDeviceTree.Run(args, new BoardDeviceTree
{
    Chip = ST.STM32.STM32H7.STM32H723.STM32H723ZGT6.Chip,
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
    Dma = new(Rx: Dma1Stream.Stream0, Tx: Dma1Stream.Stream1),
    Uart = new BoardUart
    {
        Instance = H723Common.USART1,
        Tx = STM32H723ZGT6.PA9,
        Rx = STM32H723ZGT6.PA10,
        PinPull = UartPinPull.Up,
        PinDrive = UartPinDrive.PushPull,
        PinSpeed = UartPinSpeed.VeryHigh,
        Path = "/dev/uart0",
        KernelSource = Usart1ClockSource.Pclk2,
        ExpectedKernelHz = 137_500_000,
        BaudRate = 921600,
        RxTransport = UartTransport.Irq,
        TxTransport = UartTransport.Irq,
        RxRingBytes = 256,
        RxChunkBytes = 64,
        PacketSlots = 2,
        PacketBytes = 64,
        MetadataReceivers = 4,
        SessionSlots = 1,
        RequestSlots = 2,
        Subscribers = 4,
        CopyTxBytes = 128,
        DiagnosticReceipts = 8,
        RxEvents = 8,
        ResultBytesPerRequest = 64,
        DescriptorBytesPerRequest = 64
    },
    Nvic = new(Usart1: 8, RxDma: 8, TxDma: 8)
});
