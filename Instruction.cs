namespace PS1Emu;

public readonly record struct Instruction(UInt32 Raw)
{
    //return bits [31:26] of the instruction
    public UInt32 Function() => Raw >> 26;

    //jump target stored in bits [25:0]
    public UInt32 ImmJump() => Raw & 0x03FF_FFFF;

    //return source register index in bits [25:21]
    public UInt32 S() => (Raw >> 21) & 0x1F;

    //return coprocessor opcode in bits [25:21]
    public UInt32 CopOpcode() => (Raw >> 21) & 0x1F;

    //return target register index in bits [20:16]
    public UInt32 T() => (Raw >> 16) & 0x1F;

    //return immediate value in bits [15:0]
    public UInt32 Imm() => Raw & 0xFFFF;

    //return immediate value in bits [15:0] as a sign-extended 32-bit value
    public UInt32 ImmSe()
    {
        Int16 v = (Int16)(Raw & 0xFFFF);
        return (UInt32)(Int32)v;
    }

    //return destination register index in bits [15:11]
    public UInt32 D() => (Raw >> 11) & 0x1F;

    //return bits [5:0] of the instruction
    public UInt32 Subfunction() => Raw & 0x3F;

    //shift immediate values are stored in bits [10:6]
    public UInt32 Shift() => (Raw >> 6) & 0x1F;
}
