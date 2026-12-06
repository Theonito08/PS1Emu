namespace PS1Emu;

public class Gpu
{
    //TextureDepth values
    public const byte TextureDepth4Bit = 0;
    public const byte TextureDepth8Bit = 1;
    public const byte TextureDepth15Bit = 2;

    //Field values
    public const byte FieldBottom = 0;
    public const byte FieldTop = 1;

    //VerticalRes values
    public const byte VerticalRes240Lines = 0;
    public const byte VerticalRes480Lines = 1;

    //VMode values
    public const byte VModeNtsc = 0;
    public const byte VModePal = 1;

    //DisplayDepth values
    public const byte DisplayDepth15Bits = 0;
    public const byte DisplayDepth24Bits = 1;

    //DmaDirection values
    public const byte DmaDirectionOff = 0;
    public const byte DmaDirectionFifo = 1;
    public const byte DmaDirectionCpuToGp0 = 2;
    public const byte DmaDirectionVRamToCpu = 3;

    //texture page base X coordinate (4 bits, 64 byte increment)
    private byte _pageBaseX = 0;
    //texture page base Y coordinate (1 bit, 256 line increment)
    private byte _pageBaseY = 0;
    //semi-transparency mode
    private byte _semiTransparency = 0;
    //texture page color depth
    private byte _textureDepth = TextureDepth4Bit;
    //enable dithering from 24 to 15 bits RGB
    private bool _dithering = false;
    //allow drawing to the display area
    private bool _drawToDisplay = false;
    //force "mask" bit of the pixel to 1 when writing to VRAM
    private bool _forceSetMaskBit = false;
    //don't draw to pixels which have the "mask" bit set
    private bool _preserveMaskedPixels = false;
    //currently displayed field
    private byte _field = FieldTop;
    //when true all textures are disabled
    private bool _textureDisable = false;
    //video output horizontal resolution (bits [18:16] of GPUSTAT)
    private byte _hres = 0;
    //video output vertical resolution
    private byte _vres = VerticalRes240Lines;
    //video mode
    private byte _vmode = VModeNtsc;
    //display area color depth
    private byte _displayDepth = DisplayDepth15Bits;
    //output interlaced video signal instead of progressive
    private bool _interlaced = false;
    //disable the display
    private bool _displayDisabled = true;
    //true when the interrupt is active
    private bool _interrupt = false;
    //DMA request direction
    private byte _dmaDirection = DmaDirectionOff;

    private static byte HorizontalResFromFields(byte hr1, byte hr2)
    {
        return (byte)((hr2 & 1) | ((hr1 & 3) << 1));
    }

    //retrieve value of the status register (GPUSTAT)
    public UInt32 Status()
    {
        UInt32 r = 0;

        r |= ((UInt32)_pageBaseX) << 0;
        r |= ((UInt32)_pageBaseY) << 4;
        r |= ((UInt32)_semiTransparency) << 5;
        r |= ((UInt32)_textureDepth) << 7;
        r |= (_dithering ? 1u : 0u) << 9;
        r |= (_drawToDisplay ? 1u : 0u) << 10;
        r |= (_forceSetMaskBit ? 1u : 0u) << 11;
        r |= (_preserveMaskedPixels ? 1u : 0u) << 12;
        r |= ((UInt32)_field) << 13;
        //bit 14: not supported
        r |= (_textureDisable ? 1u : 0u) << 15;
        r |= ((UInt32)_hres) << 16;
        r |= ((UInt32)_vres) << 19;
        r |= ((UInt32)_vmode) << 20;
        r |= ((UInt32)_displayDepth) << 21;
        r |= (_interlaced ? 1u : 0u) << 22;
        r |= (_displayDisabled ? 1u : 0u) << 23;
        r |= (_interrupt ? 1u : 0u) << 24;

        //for now we pretend that the GPU is always ready:
        //ready to receive command
        r |= 1u << 26;
        //ready to send VRAM to CPU
        r |= 1u << 27;
        //ready to receive DMA block
        r |= 1u << 28;

        r |= ((UInt32)_dmaDirection) << 29;

        //bit 31 should change depending on the currently drawn line
        r |= 0u << 31;

        UInt32 dmaRequest = _dmaDirection switch
        {
            DmaDirectionOff => 0,
            DmaDirectionFifo => 1,
            DmaDirectionCpuToGp0 => (r >> 28) & 1,
            DmaDirectionVRamToCpu => (r >> 27) & 1,
            _ => 0
        };

        r |= dmaRequest << 25;

        return r;
    }

    //mirror textured rectangles along the x axis
    private bool _rectangleTextureXFlip = false;
    //mirror textured rectangles along the y axis
    private bool _rectangleTextureYFlip = false;

    //handle writes to the GP0 command register
    public void Gp0(UInt32 val)
    {
        UInt32 opcode = (val >> 24) & 0xff;

        switch (opcode)
        {
            case 0xe1:
                Gp0DrawMode(val);
                break;

            default:
                throw new NotImplementedException($"Unhandled GP0 command 0x{val:x8}");
        }
    }

    //GP0(0xE1) command
    private void Gp0DrawMode(UInt32 val)
    {
        _pageBaseX = (byte)(val & 0xf);
        _pageBaseY = (byte)((val >> 4) & 1);
        _semiTransparency = (byte)((val >> 5) & 3);

        UInt32 depth = (val >> 7) & 3;
        _textureDepth = depth switch
        {
            0 => TextureDepth4Bit,
            1 => TextureDepth8Bit,
            2 => TextureDepth15Bit,
            _ => throw new NotImplementedException($"Unhandled texture depth {depth}")
        };

        _dithering = ((val >> 9) & 1) != 0;
        _drawToDisplay = ((val >> 10) & 1) != 0;
        _textureDisable = ((val >> 11) & 1) != 0;
        _rectangleTextureXFlip = ((val >> 12) & 1) != 0;
        _rectangleTextureYFlip = ((val >> 13) & 1) != 0;
    }

}
