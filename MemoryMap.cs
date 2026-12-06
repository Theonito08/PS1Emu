namespace PS1Emu;

public static class MemoryMap
{
    //mask array used to strip the region bits of the address. the mask is
    //selected using the 3 MSBs of the address so each entry effectively
    //matches 512MB of the address space. KSEG2 is not touched since it
    //doesn't share anything with the other regions.
    private static readonly UInt32[] RegionMask =
    [
        //KUSEG: 2048MB
        0xffff_ffff, 0xffff_ffff, 0xffff_ffff, 0xffff_ffff,
        //KSEG0: 512MB
        0x7fff_ffff,
        //KSEG1: 512MB
        0x1fff_ffff,
        //KSEG2: 1024MB
        0xffff_ffff, 0xffff_ffff,
    ];

    //mask a CPU address to remove the region bits.
    public static UInt32 MaskRegion(UInt32 addr)
    {
        //index address space in 512MB chunks
        UInt32 index = addr >> 29;
        return addr & RegionMask[index];
    }

    public readonly record struct Range(uint Start, uint Length)
    {
        //return true and output "offset" if "addr" is contained in this range.
        public bool Contains(uint addr, out UInt32 offset)
        {
            if (addr >= Start && addr < Start + Length)
            {
                offset = addr - Start;
                return true;
            }

            offset = 0;
            return false;
        }
    }

    //main RAM (physical address)
    public static readonly Range Ram = new(0x0000_0000, 2 * 1024 * 1024);

    //BIOS ROM (physical address)
    public static readonly Range Bios = new(0x1fc0_0000, 512 * 1024);

    //memory latency and expansion mapping
    public static readonly Range MemControl = new(0x1f80_1000, 36);

    //has something to do with RAM config, configured by the BIOS
    public static readonly Range RAM_SIZE = new(0x1f80_1060, 4);

    //cache control register (full address since it's in KSEG2)
    public static readonly Range CacheControl = new(0xfffe_0130, 4);

    //SPU registers
    public static readonly Range SPU = new(0x1f80_1c00, 640);

    // Expansion region 1
    public static readonly Range Expansion1 = new(0x1f00_0000, 512 * 1024);

    // Expansion region 2
    public static readonly Range Expansion2 = new(0x1f80_2000, 66);

    //interrupt Control registers (status and mask)
    public static readonly Range IrqControl = new(0x1f80_1070, 8);

    //timer registers
    public static readonly Range Timers = new(0x1f801100, 48);

    //direct memory access registers
    public static readonly Range DMA = new(0x1f801080, 0x80);

    //GPU registers
    public static readonly Range GPU = new(0x1f801810, 8);
}
