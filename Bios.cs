namespace PS1Emu;
public class Bios
{
    // BIOS images are always 512KB in length
    public const int BiosSize = 512 * 1024;

    // BIOS memory
    private readonly byte[] _data;

    private Bios(byte[] data)
    {
        _data = data;
    }

    // Load a BIOS image from the file located at "path"
    public static Bios Load(string path)
    {
        byte[] data = File.ReadAllBytes(path);

        if (data.Length != BiosSize)
        {
            throw new InvalidDataException($"Invalid BIOS size: expected {BiosSize} bytes, got {data.Length} bytes.");
        }

        return new Bios(data);
    }

    // Fetch byte at offset
    public byte Load8(UInt32 offset) => _data[offset];


    // Fetch the 32-bit little-endian word at "offset"
    public uint Load32(uint offset)
    {
        int index = (int)offset;

        uint b0 = _data[index + 0];
        uint b1 = _data[index + 1];
        uint b2 = _data[index + 2];
        uint b3 = _data[index + 3];

        return b0 | (b1 << 8) | (b2 << 16) | (b3 << 24);
    }
}
