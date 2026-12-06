using System.Buffers.Binary;

namespace PS1Emu;

public class Ram
{
    //main RAM is 2MB in length
    public const int RamSize = 2 * 1024 * 1024;

    //RAM buffer
    private readonly byte[] _data;

    public Ram()
    {
        //default RAM contents are uninitialized garbage
        _data = new byte[RamSize];
        Array.Fill(_data, (byte)0xca);
    }

    //store the byte val into offset
    public void Store8(UInt32 offset, byte val) => _data[offset] = val;

    //fetch the byte at offset
    public byte Load8(UInt32 offset) => _data[offset];

    //store the 16-bit little-endian halfword val into offset
    public void Store16(UInt32 offset, UInt16 val)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(_data.AsSpan((int)offset), val);
    }

    //fetch the 16-bit little-endian halfword at offset
    public UInt16 Load16(UInt32 offset)
    {
        return BinaryPrimitives.ReadUInt16LittleEndian(_data.AsSpan((int)offset));
    }


    //fetch the 32-bit little-endian word at offset
    public UInt32 Load32(UInt32 offset)
    {
        return BinaryPrimitives.ReadUInt32LittleEndian(_data.AsSpan((int)offset));
    }

    //store the 32-bit little-endian word val into offset
    public void Store32(UInt32 offset, UInt32 val)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(_data.AsSpan((int)offset), val);
    }
}
