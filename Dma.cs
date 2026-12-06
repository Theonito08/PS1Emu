namespace PS1Emu;

public class Dma
{
    //DMA transfer directions
    public const UInt32 DirectionToRam = 0;
    public const UInt32 DirectionFromRam = 1;

    //DMA transfer steps
    public const UInt32 StepIncrement = 0;
    public const UInt32 StepDecrement = 1;

    //DMA transfer synchronization modes
    public const UInt32 SyncManual = 0;
    public const UInt32 SyncRequest = 1;
    public const UInt32 SyncLinkedList = 2;

    //per-channel data
    public class Channel
    {
        public bool Enable { get; private set; } = false;
        public UInt32 Direction { get; private set; } = DirectionToRam;
        public UInt32 Step { get; private set; } = StepIncrement;
        public UInt32 Sync { get; private set; } = SyncManual;

        //used to start the DMA transfer when Sync is Manual
        public bool Trigger { get; private set; } = false;

        //if true the DMA "chops" the transfer and lets the CPU run in the gaps
        public bool Chop { get; private set; } = false;

        //chopping DMA window size (log2 number of words)
        public byte ChopDmaSz { get; private set; } = 0;
        //chopping CPU window size (log2 number of cycles)
        public byte ChopCpuSz { get; private set; } = 0;

        //unknown 2 RW bits in configuration register
        private byte _dummy = 0;

        //DMA start address (only bits [0:23] are significant so only 16MB are addressable by the DMA)
        public UInt32 Base { get; private set; } = 0;

        //size of a block in words
        public UInt16 BlockSize { get; private set; } = 0;
        //block count, only used when Sync is Request
        public UInt16 BlockCount { get; private set; } = 0;

        //return true if the channel has been started
        public bool Active()
        {
            //in manual sync mode the CPU must set the "trigger" bit to start the transfer
            bool trigger = Sync == SyncManual ? Trigger : true;
            return Enable && trigger;
        }
        public void SetBase(UInt32 val)
        {
            Base = val & 0xffffff;
        }

        //retrieve value of the Block Control register
        public UInt32 BlockControl()
        {
            UInt32 bs = BlockSize;
            UInt32 bc = BlockCount;
            return (bc << 16) | bs;
        }

        //set value of the Block Control register
        public void SetBlockControl(UInt32 val)
        {
            BlockSize = (UInt16)val;
            BlockCount = (UInt16)(val >> 16);
        }

        public UInt32 Control()
        {
            UInt32 r = 0;

            r |= Direction << 0;
            r |= Step << 1;
            r |= (Chop ? 1u : 0u) << 8;
            r |= Sync << 9;
            r |= ((UInt32)ChopDmaSz) << 16;
            r |= ((UInt32)ChopCpuSz) << 20;
            r |= (Enable ? 1u : 0u) << 24;
            r |= (Trigger ? 1u : 0u) << 28;
            r |= ((UInt32)_dummy) << 29;

            return r;
        }

        public void SetControl(UInt32 val)
        {
            Direction = (val & 1) != 0 ? DirectionFromRam : DirectionToRam;
            Step = ((val >> 1) & 1) != 0 ? StepDecrement : StepIncrement;
            Chop = ((val >> 8) & 1) != 0;

            UInt32 syncMode = (val >> 9) & 3;
            Sync = syncMode switch
            {
                0 => SyncManual,
                1 => SyncRequest,
                2 => SyncLinkedList,
                _ => throw new NotImplementedException($"Unknown DMA sync mode {syncMode}")
            };

            ChopDmaSz = (byte)((val >> 16) & 7);
            ChopCpuSz = (byte)((val >> 20) & 7);
            Enable = ((val >> 24) & 1) != 0;
            Trigger = ((val >> 28) & 1) != 0;
            _dummy = (byte)((val >> 29) & 3);
        }

        //return the DMA transfer size in words or null for linked list mode
        public UInt32? TransferSize()
        {
            UInt32 bs = BlockSize;
            UInt32 bc = BlockCount;

            return Sync switch
            {
                //for manual mode only the block size is used
                SyncManual => bs,
                //in DMA request mode we must transfer bc blocks
                SyncRequest => bc * bs,
                //in linked list mode the size is not known ahead of time:
                //we stop when we encounter the "end of list" marker (0xffffff)
                SyncLinkedList => null,
                _ => null
            };
        }

        //set the channel status to "completed" state
        public void Done()
        {
            Enable = false;
            Trigger = false;
            //XXX need to set the correct value for the other fields (in particular interrupts)
        }
    }

    //DMA control register (reset value taken from the Nocash PSX spec)
    public UInt32 Control { get; set; } = 0x07654321;

    //master IRQ enable
    private bool _irqEn = false;
    //IRQ enable for individual channels
    private byte _channelIrqEn = 0;
    //IRQ flags for individual channels
    private byte _channelIrqFlags = 0;
    //when set the interrupt is active unconditionally (even if _irqEn is false)
    private bool _forceIrq = false;
    //bits [5:0] of the interrupt register are RW, preserve and return untouched
    private byte _irqDummy = 0;

    //the 7 channel instances
    private readonly Channel[] _channels = new Channel[7];

    public Dma()
    {
        for (int i = 0; i < 7; i++)
        {
            _channels[i] = new Channel();
        }
    }

    public Channel GetChannel(UInt32 port)
    {
        if (port > 6) throw new ArgumentOutOfRangeException(nameof(port), $"Invalid DMA port {port}");
        return _channels[port];
    }

    //return the status of the DMA interrupt
    private bool Irq()
    {
        byte channelIrq = (byte)(_channelIrqFlags & _channelIrqEn);
        return _forceIrq || (_irqEn && channelIrq != 0);
    }

    //retrieve the value of the interrupt register
    public UInt32 Interrupt()
    {
        UInt32 r = 0;

        r |= _irqDummy;
        r |= (_forceIrq ? 1u : 0u) << 15;
        r |= ((UInt32)_channelIrqEn) << 16;
        r |= (_irqEn ? 1u : 0u) << 23;
        r |= ((UInt32)_channelIrqFlags) << 24;
        r |= (Irq() ? 1u : 0u) << 31;

        return r;
    }

    //set the value of the interrupt register
    public void SetInterrupt(UInt32 val)
    {
        //unknown what bits [5:0] do
        _irqDummy = (byte)(val & 0x3f);
        _forceIrq = ((val >> 15) & 1) != 0;
        _channelIrqEn = (byte)((val >> 16) & 0x7f);
        _irqEn = ((val >> 23) & 1) != 0;

        //writing 1 to a flag resets it
        byte ack = (byte)((val >> 24) & 0x3f);
        _channelIrqFlags &= (byte)~ack;
    }
}
