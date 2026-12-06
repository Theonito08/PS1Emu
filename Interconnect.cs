namespace PS1Emu;

public class Interconnect
{
    //basic Input/Output memory
    private readonly Bios _bios;

    //main RAM
    private readonly Ram _ram;

    //DMA registers
    private readonly Dma _dma;

    //gpu
    private readonly Gpu _gpu;

    public Interconnect(Bios bios)
    {
        _bios = bios;
        _ram = new Ram();
        _dma = new Dma();
        _gpu = new Gpu();
    }

    //store 16-bit halfword val into addr
    public void Store16(UInt32 addr, UInt16 val)
    {
        if (addr % 2 != 0)
        {
            throw new InvalidOperationException($"Unaligned store16 address: 0x{addr:x8}");
        }

        UInt32 absAddr = MemoryMap.MaskRegion(addr);

        if (MemoryMap.SPU.Contains(absAddr, out UInt32 offset))
        {
            Console.WriteLine($"Unhandled write to SPU register 0x{offset:x}");
            return;
        }
        if (MemoryMap.Timers.Contains(absAddr, out offset))
        {
            Console.WriteLine($"Unhandled write to timer register 0x{offset:x}");
            return;
        }
        if (MemoryMap.Ram.Contains(absAddr, out offset))
        {
            _ram.Store16(offset, val);
            return;
        }
        if (MemoryMap.IrqControl.Contains(absAddr, out offset))
        {
            Console.WriteLine($"IRQ control write 0x{offset:x}, 0x{val:x4}");
            return;
        }
        throw new NotImplementedException($"Unhandled store16 into address 0x{addr:x8}");
    }

    //load 16-bit halfword at addr
    public UInt16 Load16(UInt32 addr)
    {
        if (addr % 2 != 0)
        {
            throw new InvalidOperationException($"Unaligned load16 address: 0x{addr:x8}");
        }

        UInt32 absAddr = MemoryMap.MaskRegion(addr);

        if (MemoryMap.Ram.Contains(absAddr, out UInt32 offset))
        {
            return _ram.Load16(offset);
        }

        if (MemoryMap.SPU.Contains(absAddr, out _))
        {
            Console.WriteLine($"Unhandled read from SPU register 0x{absAddr:x8}");
            return 0;
        }
        if (MemoryMap.IrqControl.Contains(absAddr, out offset))
        {
            Console.WriteLine($"IRQ control read 0x{offset:x}");
            return 0;
        }
        throw new NotImplementedException($"Unhandled load16 at address 0x{addr:x8}");
    }

    public void Store8(UInt32 addr, byte val)
    {
        UInt32 absAddr = MemoryMap.MaskRegion(addr);

        if (MemoryMap.Ram.Contains(absAddr, out UInt32 offset))
        {
            _ram.Store8(offset, val);
            return;
        }

        if (MemoryMap.Expansion2.Contains(absAddr, out offset))
        {
            Console.WriteLine($"Unhandled write to expansion 2 register 0x{offset:x}");
            return;
        }

        throw new NotImplementedException($"Unhandled store8 into address 0x{addr:x8}");
    }

    //load byte at addr
    public byte Load8(UInt32 addr)
    {
        UInt32 absAddr = MemoryMap.MaskRegion(addr);

        if (MemoryMap.Ram.Contains(absAddr, out UInt32 offset))
        {
            return _ram.Load8(offset);
        }

        if (MemoryMap.Bios.Contains(absAddr, out offset))
        {
            return _bios.Load8(offset);
        }

        if (MemoryMap.Expansion1.Contains(absAddr, out _))
        {
            //no expansion implemented
            return 0xff;
        }

        throw new NotImplementedException($"Unhandled load8 at address 0x{addr:x8}");
    }

    //load 32-bit word at addr
    public UInt32 Load32(UInt32 addr)
    {
        if (addr % 4 != 0) throw new InvalidOperationException($"Unaligned load32 address: 0x{addr:x8}");

        UInt32 absAddr = MemoryMap.MaskRegion(addr);

        if (MemoryMap.Ram.Contains(absAddr, out UInt32 offset)) return _ram.Load32(offset);
        if (MemoryMap.Bios.Contains(absAddr, out offset)) return _bios.Load32(offset);
        if (MemoryMap.IrqControl.Contains(absAddr, out offset))
        {
            Console.WriteLine($"IRQ control read 0x{offset:x}");
            return 0;
        }
        if (MemoryMap.DMA.Contains(absAddr, out offset))
        {
            return DmaReg(offset);
        }
        if (MemoryMap.GPU.Contains(absAddr, out offset))
        {
            return offset switch
            {
                4 => _gpu.Status(),
                _ => throw new NotImplementedException($"Unhandled GPU read 0x{offset:x}")
            };
        }

        throw new NotImplementedException($"Unhandled fetch32 at address 0x{addr:X8}");
    }

    //store 32-bit word val into addr
    public void Store32(UInt32 addr, UInt32 val)
    {
        if (addr % 4 != 0)
        {
            throw new InvalidOperationException($"Unaligned store32 address: 0x{addr:x8}");
        }

        UInt32 absAddr = MemoryMap.MaskRegion(addr);

        if (MemoryMap.Ram.Contains(absAddr, out UInt32 offset))
        {
            _ram.Store32(offset, val);
            return;
        }
        if (MemoryMap.RAM_SIZE.Contains(absAddr, out _))
        {
            Console.WriteLine($"Unhandled write to RAM_SIZE register (val = 0x{val:x8})");
            return;
        }
        if (MemoryMap.CacheControl.Contains(absAddr, out _))
        {
            Console.WriteLine($"Unhandled write to CACHE_CONTROL register (val = 0x{val:x8})");
            return;
        }
        if (MemoryMap.IrqControl.Contains(absAddr, out offset))
        {
            Console.WriteLine($"IRQ control: 0x{offset:x} <- 0x{val:x8}");
            return;
        }
        if (MemoryMap.DMA.Contains(absAddr, out offset))
        {
            SetDmaReg(offset, val);
            return;
        }
        if (MemoryMap.GPU.Contains(absAddr, out offset))
        {
            Console.WriteLine($"GPU write 0x{offset:x}: 0x{val:x8}");
            return;
        }
        if (MemoryMap.Timers.Contains(absAddr, out offset))
        {
            Console.WriteLine($"Unhandled write to timer register 0x{offset:x}: 0x{val:x8}");
            return;
        }

        if (MemoryMap.MemControl.Contains(absAddr, out offset))
        {
            switch (offset)
            {
                case 0: //expansion 1 base address
                    if (val != 0x1f00_0000) throw new InvalidOperationException($"Bad expansion 1 base address: 0x{val:x8}");
                    break;

                case 4: //expansion 2 base address
                    if (val != 0x1f80_2000) throw new InvalidOperationException($"Bad expansion 2 base address: 0x{val:x8}");
                    break;

                default:
                    Console.WriteLine($"Unhandled write to MEM_CONTROL register (offset = 0x{offset:x2}, val = 0x{val:x8})");
                    break;
            }
            return;
        }

        throw new NotImplementedException($"Unhandled store32 into address 0x{addr:x8}");
    }

    //DMA register read
    private UInt32 DmaReg(UInt32 offset)
    {
        UInt32 major = (offset & 0x70) >> 4;
        UInt32 minor = offset & 0xf;

        switch (major)
        {
            //per-channel registers
            case <= 6:
                var channel = _dma.GetChannel(major);
                return minor switch
                {
                    0 => channel.Base,
                    4 => channel.BlockControl(),
                    8 => channel.Control(),
                    _ => throw new NotImplementedException($"Unhandled DMA read at 0x{offset:x}")
                };

            //common DMA registers
            case 7:
                return minor switch
                {
                    0 => _dma.Control,
                    4 => _dma.Interrupt(),
                    _ => throw new NotImplementedException($"Unhandled DMA read at 0x{offset:x}")
                };

            default:
                throw new NotImplementedException($"Unhandled DMA read at 0x{offset:x}");
        }
    }

    //DMA register write
    //DMA register write
    private void SetDmaReg(UInt32 offset, UInt32 val)
    {
        UInt32 major = (offset & 0x70) >> 4;
        UInt32 minor = offset & 0xf;

        UInt32? activePort = null;

        switch (major)
        {
            //per-channel registers
            case <= 6:
                var channel = _dma.GetChannel(major);
                switch (minor)
                {
                    case 0:
                        channel.SetBase(val);
                        break;
                    case 4:
                        channel.SetBlockControl(val);
                        break;
                    case 8:
                        channel.SetControl(val);
                        break;
                    default:
                        throw new NotImplementedException($"Unhandled DMA write 0x{offset:x}: 0x{val:x8}");
                }

                if (channel.Active())
                {
                    activePort = major;
                }
                break;

            //common DMA registers
            case 7:
                switch (minor)
                {
                    case 0:
                        _dma.Control = val;
                        break;
                    case 4:
                        _dma.SetInterrupt(val);
                        break;
                    default:
                        throw new NotImplementedException($"Unhandled DMA write 0x{offset:x}: 0x{val:x8}");
                }
                break;

            default:
                throw new NotImplementedException($"Unhandled DMA write 0x{offset:x}: 0x{val:x8}");
        }

        if (activePort is UInt32 port)
        {
            DoDma(port);
        }
    }

    //execute DMA transfer for a port
    private void DoDma(UInt32 port)
    {
        //DMA transfer has been started, for now process everything in one pass
        switch (_dma.GetChannel(port).Sync)
        {
            case Dma.SyncLinkedList:
                DoDmaLinkedList(port);
                break;
            default:
                DoDmaBlock(port);
                break;
        }
    }

    //emulate DMA transfer for linked list synchronization mode
    private void DoDmaLinkedList(UInt32 port)
    {
        var channel = _dma.GetChannel(port);

        UInt32 addr = channel.Base & 0x1ffffc;

        if (channel.Direction == Dma.DirectionToRam)
        {
            throw new InvalidOperationException("Invalid DMA direction for linked list mode");
        }

        //GPU port is 2
        if (port != 2)
        {
            throw new NotImplementedException($"Attempted linked list DMA on port {port}");
        }

        while (true)
        {
            //in linked list mode, each entry starts with a "header" word.
            //the high byte contains the number of words in the "packet" (not counting the header word)
            UInt32 header = _ram.Load32(addr);

            UInt32 remsz = header >> 24;

            while (remsz > 0)
            {
                addr = (addr + 4) & 0x1ffffc;

                UInt32 command = _ram.Load32(addr);

                Console.WriteLine($"GPU command 0x{command:x8}");

                remsz -= 1;
            }

            //the end-of-table marker is usually 0xffffff, bit 23 signals the end
            if ((header & 0x800000) != 0)
            {
                break;
            }

            addr = header & 0x1ffffc;
        }

        channel.Done();
    }
    private void DoDmaBlock(UInt32 port)
    {
        var channel = _dma.GetChannel(port);

        UInt32 increment = channel.Step == Dma.StepIncrement ? 4u : unchecked((UInt32)(-4));
        UInt32 addr = channel.Base;

        //transfer size in words
        UInt32 remsz = channel.TransferSize() ?? throw new InvalidOperationException("Couldn't figure out DMA block transfer size");

        while (remsz > 0)
        {
            UInt32 curAddr = addr & 0x1ffffc;

            switch (channel.Direction)
            {
                case Dma.DirectionFromRam:
                    UInt32 srcWord = _ram.Load32(curAddr);

                    switch (port)
                    {
                        //GPU port is 2
                        case 2:
                            Console.WriteLine($"GPU data 0x{srcWord:x8}");
                            break;

                        default:
                            throw new NotImplementedException($"Unhandled DMA destination port {port}");
                    }
                    break;

                case Dma.DirectionToRam:
                    srcWord = port switch
                    {
                        //clear ordering table (port 6 = Otc)
                        6 => remsz switch
                        {
                            //last entry contains the end of table marker
                            1 => 0xffffff,
                            //pointer to the previous entry
                            _ => unchecked(addr - 4) & 0x1fffff
                        },
                        _ => throw new NotImplementedException($"Unhandled DMA source port {port}")
                    };

                    _ram.Store32(curAddr, srcWord);
                    break;

                default:
                    throw new NotImplementedException($"Unhandled DMA direction {channel.Direction}");
            }

            addr = unchecked(addr + increment);
            remsz -= 1;
        }

        channel.Done();
    }
}
