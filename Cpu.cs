using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace PS1Emu;

public class CPU
{
    private UInt32 _pc;

    private const UInt32 ExceptionSysCall = 0x8; //ashton?!
    private const UInt32 ExceptionLoadAddressError = 0x4;
    private const UInt32 ExceptionStoreAddressError = 0x5;
    private const UInt32 ExceptionOverflow = 0xc;
    private const UInt32 ExceptionBreak = 0x9;
    private const UInt32 ExceptionCoprocessorError = 0xb;
    private const UInt32 ExceptionIllegalInstruction = 0xa;

    //set by the current instruction if a branch occurred and the next instruction will be in the delay slot
    private bool _branch = false;
    //set if the current instruction executes in the delay slot
    private bool _delaySlot = false;

    //HI register for division remainder and multiplication high result
    private UInt32 _hi = 0x00abcdef;
    //LO register for division quotient and multiplication low result
    private UInt32 _lo = 0x00abcdef;


    //next value for the PC, used to simulate the branch delay slot
    private UInt32 _nextPc;
    //address of the instruction currently being executed, used for setting EPC in exceptions
    private UInt32 _currentPc;

    //cop0 register 12: status register
    private UInt32 _sr = 0;
    //cop0 register 13: cause register
    private UInt32 _cause = 0;
    //cop0 register 14: EPC
    private UInt32 _epc = 0;

    // general purpose registers (input set)
    private readonly UInt32[] _regs = new UInt32[32];
    // 2nd set of registers used to emulate the load delay slot accurately (output set)
    private readonly UInt32[] _outRegs = new UInt32[32];
    // load initiated by the previous instruction
    private (UInt32 Reg, UInt32 Val) _load = (0, 0);

    private readonly Interconnect _interconnect;

    public CPU(Interconnect interconnect)
    {
        //reset values at the beginning of the BIOS
        _pc = 0xbfc00000;
        _nextPc = _pc + 4;
        _interconnect = interconnect;

        Array.Fill(_regs, (UInt32)0x00abcdef);
        _regs[0] = 0;

        Array.Copy(_regs, _outRegs, 32);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private UInt32 Reg(UInt32 index) => _regs[index];

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void SetReg(UInt32 index, UInt32 val)
    {
        _outRegs[index] = val;
        // $zero is ALWAYS 0, we love $zero
        _outRegs[0] = 0;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Store16(UInt32 addr, UInt16 val) => _interconnect.Store16(addr, val);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private UInt16 Load16(UInt32 addr) => _interconnect.Load16(addr);


    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Store8(UInt32 addr, byte val) => _interconnect.Store8(addr, val);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private byte Load8(UInt32 addr) => _interconnect.Load8(addr);


    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void Store32(UInt32 addr, UInt32 val) => _interconnect.Store32(addr, val);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private UInt32 Load32(UInt32 address) => _interconnect.Load32(address);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void JumpTo(UInt32 target)
    {
        _nextPc = target;
        _branch = true;
    }

    public void RunNextInstruction()
    {
        //save the address of the current instruction to save in EPC in case of an exception
        _currentPc = _pc;

        if (_currentPc % 4 != 0)
        {
            //PC is not correctly aligned!
            Exception(ExceptionLoadAddressError);
            return;
        }

        //fetch instruction at PC
        var instruction = new Instruction(Load32(_pc));

        //increment next PC to point to the next instruction
        _pc = _nextPc;
        _nextPc = unchecked(_nextPc + 4);

        //if the last instruction was a branch then we're in the delay slot
        _delaySlot = _branch;
        _branch = false;

        //execute the pending load (if any, otherwise it writes to $zero which is a NOP)
        var (reg, val) = _load;
        SetReg(reg, val);

        //reset the load to target register 0 for the next instruction
        _load = (0, 0);

        DecodeAndExecute(instruction);

        //copy the output registers as input for the next instruction
        Array.Copy(_outRegs, _regs, 32);
    }

    private void DecodeAndExecute(Instruction instruction)
    {
        switch (instruction.Function())
        {
            case 0b000000:
                switch (instruction.Subfunction())
                {
                    case 0b000000:
                        OpSll(instruction);
                        break;
                    case 0b000010:
                        OpSrl(instruction);
                        break;
                    case 0b000011:
                        OpSra(instruction);
                        break;
                    case 0b000100:
                        OpSllv(instruction);
                        break;
                    case 0b000110:
                        OpSrlv(instruction);
                        break;
                    case 0b000111:
                        OpSrav(instruction);
                        break;
                    case 0b001000:
                        OpJr(instruction);
                        break;
                    case 0b001001:
                        OpJalr(instruction);
                        break;
                    case 0b001100:
                        OpSyscall();
                        break;
                    case 0b001101:
                        OpBreak();
                        break;
                    case 0b010000:
                        OpMfhi(instruction);
                        break;
                    case 0b010001:
                        OpMthi(instruction);
                        break;
                    case 0b010010:
                        OpMflo(instruction);
                        break;
                    case 0b010011:
                        OpMtlo(instruction);
                        break;
                    case 0b011000:
                        OpMult(instruction);
                        break;
                    case 0b011001:
                        OpMultu(instruction);
                        break;
                    case 0b011010:
                        OpDiv(instruction);
                        break;
                    case 0b011011:
                        OpDivu(instruction);
                        break;
                    case 0b100000:
                        OpAdd(instruction);
                        break;
                    case 0b100001:
                        OpAddu(instruction);
                        break;
                    case 0b100010:
                        OpSub(instruction);
                        break;
                    case 0b100011:
                        OpSubu(instruction);
                        break;
                    case 0b100100:
                        OpAnd(instruction);
                        break;
                    case 0b100101:
                        OpOr(instruction);
                        break;
                    case 0b100110:
                        OpXor(instruction);
                        break;
                    case 0b100111:
                        OpNor(instruction);
                        break;
                    case 0b101010:
                        OpSlt(instruction);
                        break;
                    case 0b101011:
                        OpSltu(instruction);
                        break;
                    default:
                        OpIllegal(instruction);
                        break;
                }
                break;
            case 0b000001:
                OpBxx(instruction);
                break;
            case 0b000010:
                OpJ(instruction);
                break;
            case 0b000011:
                OpJal(instruction);
                break;
            case 0b000100:
                OpBeq(instruction);
                break;
            case 0b000101:
                OpBne(instruction);
                break;
            case 0b000110:
                OpBlez(instruction);
                break;
            case 0b000111:
                OpBgtz(instruction);
                break;
            case 0b001000:
                OpAddi(instruction);
                break;
            case 0b001001:
                OpADDIU(instruction);
                break;
            case 0b001010:
                OpSlti(instruction);
                break;
            case 0b001011:
                OpSltiu(instruction);
                break;
            case 0b001100:
                OpAndi(instruction);
                break;
            case 0b001101:
                OpOri(instruction);
                break;
            case 0b001110:
                OpXori(instruction);
                break;
            case 0b001111:
                OpLui(instruction);
                break;
            case 0b010000:
                OpCop0(instruction);
                break;
            case 0b010001:
                OpCop1();
                break;
            case 0b010010:
                OpCop2(instruction);
                break;
            case 0b010011:
                OpCop3();
                break;
            case 0b100000:
                OpLb(instruction);
                break;
            case 0b100001:
                OpLh(instruction);
                break;
            case 0b100010:
                OpLwl(instruction);
                break;
            case 0b100011:
                OpLw(instruction);
                break;
            case 0b100100:
                OpLbu(instruction);
                break;
            case 0b100101:
                OpLhu(instruction);
                break;
            case 0b100110:
                OpLwr(instruction);
                break;
            case 0b101000:
                OpSb(instruction);
                break;
            case 0b101001:
                OpSh(instruction);
                break;
            case 0b101010:
                OpSwl(instruction);
                break;
            case 0b101011:
                OpSw(instruction);
                break;
            case 0b101110:
                OpSwr(instruction);
                break;
            case 0b110000:
                OpLwc0();
                break;
            case 0b110001:
                OpLwc1();
                break;
            case 0b110010:
                OpLwc2(instruction);
                break;
            case 0b110011:
                OpLwc3();
                break;
            case 0b111000:
                OpSwc0();
                break;
            case 0b111001:
                OpSwc1();
                break;
            case 0b111010:
                OpSwc2(instruction);
                break;
            case 0b111011:
                OpSwc3();
                break;
            default:
                OpIllegal(instruction);
                break;
        }
    }

    //load upper the immediate
    private void OpLui(Instruction instruction)
    {
        UInt32 i = instruction.Imm();
        UInt32 t = instruction.T();

        UInt32 v = i << 16;
        SetReg(t, v);
    }

    //bitwise OR the immediate
    private void OpOri(Instruction instruction)
    {
        UInt32 i = instruction.Imm();
        UInt32 t = instruction.T();
        UInt32 s = instruction.S();

        UInt32 v = Reg(s) | i;
        SetReg(t, v);
    }

    //store word
    private void OpSw(Instruction instruction)
    {
        if ((_sr & 0x10000) != 0)
        {
            //cache is isolated, ignore write
            Console.WriteLine("Ignoring store while cache is isolated");
            return;
        }

        UInt32 i = instruction.ImmSe();
        UInt32 t = instruction.T();
        UInt32 s = instruction.S();

        UInt32 addr = unchecked(Reg(s) + i);
        UInt32 v = Reg(t);

        //address must be 32-bit aligned
        if (addr % 4 == 0)
        {
            Store32(addr, v);
        }
        else
        {
            Exception(ExceptionStoreAddressError);
        }
    }

    //shift left logical
    private void OpSll(Instruction instruction)
    {
        UInt32 i = instruction.Shift();
        UInt32 t = instruction.T();
        UInt32 d = instruction.D();

        UInt32 v = Reg(t) << (int)i;

        SetReg(d, v);
    }

    //add immediate unsigned
    private void OpADDIU(Instruction instruction)
    {
        UInt32 i = instruction.ImmSe();
        UInt32 t = instruction.T();
        UInt32 s = instruction.S();

        UInt32 v = unchecked(Reg(s) + i);
        SetReg(t, v);
    }

    //jump
    private void OpJ(Instruction instruction)
    {
        UInt32 i = instruction.ImmJump();
        JumpTo((_pc & 0xf0000000) | (i << 2));
    }

    //bitwise OR
    private void OpOr(Instruction instruction)
    {
        UInt32 d = instruction.D();
        UInt32 s = instruction.S();
        UInt32 t = instruction.T();

        UInt32 v = Reg(s) | Reg(t);

        SetReg(d, v);
    }

    //coprocessor 0 opcode
    private void OpCop0(Instruction instruction)
    {
        switch (instruction.CopOpcode())
        {
            case 0b00000:
                OpMfc0(instruction);
                break;
            case 0b00100:
                OpMtc0(instruction);
                break;
            case 0b10000:
                OpRfe(instruction);
                break;

            default:
                throw new NotImplementedException($"Unhandled cop0 instruction 0x{instruction.Raw:x8}");
        }
    }

    //move to coprocessor 0
    private void OpMtc0(Instruction instruction)
    {
        UInt32 cpuR = instruction.T();
        UInt32 copR = instruction.D();

        UInt32 v = Reg(cpuR);

        switch (copR)
        {
            //breakpoint registers
            case 3:
            case 5:
            case 6:
            case 7:
            case 9:
            case 11:
                if (v != 0) throw new NotImplementedException($"Unhandled write to cop0 r{copR} (val = 0x{v:x8})");
                break;

            case 12:
                _sr = v;
                break;

            case 13: //cause register
                if (v != 0)
                {
                    throw new NotImplementedException($"Unhandled write to CAUSE register (val = 0x{v:x8})");
                }
                break;

            default:
                throw new NotImplementedException($"Unhandled cop0 register: {copR}");
        }
    }

    //branch to immediate value offset
    private void Branch(UInt32 offset)
    {
        //offset immediates are always shifted two places to the left
        //since PC addresses have to be aligned on 32 bits at all times.
        offset <<= 2;
        JumpTo(unchecked(_pc + offset));
    }

    //branch if not equal
    private void OpBne(Instruction instruction)
    {
        UInt32 i = instruction.ImmSe();
        UInt32 s = instruction.S();
        UInt32 t = instruction.T();

        if (Reg(s) != Reg(t))
        {
            Branch(i);
        }
    }

    //add immediate and check for signed overflow
    private void OpAddi(Instruction instruction)
    {
        Int32 i = (Int32)instruction.ImmSe();
        UInt32 t = instruction.T();
        Int32 s = (Int32)Reg(instruction.S());

        try
        {
            Int32 v = checked(s + i);
            SetReg(t, (UInt32)v);
        }
        catch (OverflowException)
        {
            Exception(ExceptionOverflow);
        }
    }

    //load word
    private void OpLw(Instruction instruction)
    {
        if ((_sr & 0x10000) != 0)
        {
            //cache is isolated, ignore load
            Console.WriteLine("Ignoring load while cache is isolated");
            return;
        }

        UInt32 i = instruction.ImmSe();
        UInt32 t = instruction.T();
        UInt32 s = instruction.S();

        UInt32 addr = unchecked(Reg(s) + i);

        //address must be 32-bit aligned
        if (addr % 4 == 0)
        {
            UInt32 v = Load32(addr);
            //put the load in the delay slot
            _load = (t, v);
        }
        else
        {
            Exception(ExceptionLoadAddressError);
        }
    }

    //set on less than unsigned
    private void OpSltu(Instruction instruction)
    {
        UInt32 d = instruction.D();
        UInt32 s = instruction.S();
        UInt32 t = instruction.T();

        UInt32 v = Reg(s) < Reg(t) ? 1u : 0u;
        SetReg(d, v);
    }

    //add unsigned
    private void OpAddu(Instruction instruction)
    {
        UInt32 s = instruction.S();
        UInt32 t = instruction.T();
        UInt32 d = instruction.D();

        UInt32 v = unchecked(Reg(s) + Reg(t));
        SetReg(d, v);
    }

    //store halfword
    private void OpSh(Instruction instruction)
    {
        if ((_sr & 0x10000) != 0)
        {
            //cache is isolated, ignore write
            Console.WriteLine("Ignoring store while cache is isolated");
            return;
        }

        UInt32 i = instruction.ImmSe();
        UInt32 t = instruction.T();
        UInt32 s = instruction.S();

        UInt32 addr = unchecked(Reg(s) + i);
        UInt32 v = Reg(t);

        //address must be 16-bit aligned
        if (addr % 2 == 0)
        {
            Store16(addr, (UInt16)v);
        }
        else
        {
            Exception(ExceptionStoreAddressError);
        }
    }

    //jump and link
    private void OpJal(Instruction instruction)
    {
        UInt32 ra = _nextPc;
        //store return address in $31 ($ra)
        SetReg(31, ra);
        OpJ(instruction);
    }

    //bitwise and immediate
    private void OpAndi(Instruction instruction)
    {
        UInt32 i = instruction.Imm();
        UInt32 t = instruction.T();
        UInt32 s = instruction.S();

        UInt32 v = Reg(s) & i;
        SetReg(t, v);
    }

    //store byte
    private void OpSb(Instruction instruction)
    {
        if ((_sr & 0x10000) != 0)
        {
            //cache is isolated, ignore write
            Console.WriteLine("Ignoring store while cache is isolated");
            return;
        }

        UInt32 i = instruction.ImmSe();
        UInt32 t = instruction.T();
        UInt32 s = instruction.S();

        UInt32 addr = unchecked(Reg(s) + i);
        UInt32 v = Reg(t);

        Store8(addr, (byte)v);
    }

    //jump register
    private void OpJr(Instruction instruction)
    {
        UInt32 s = instruction.S();
        JumpTo(Reg(s));
    }

    //load byte (signed)
    private void OpLb(Instruction instruction)
    {
        if ((_sr & 0x10000) != 0)
        {
            //cache is isolated, ignore load
            Console.WriteLine("Ignoring load while cache is isolated");
            return;
        }

        UInt32 i = instruction.ImmSe();
        UInt32 t = instruction.T();
        UInt32 s = instruction.S();

        UInt32 addr = unchecked(Reg(s) + i);

        //cast as sbyte then Int32 to force sign extension to 32 bits
        sbyte v = (sbyte)Load8(addr);

        //put the load in the delay slot
        _load = (t, (UInt32)(Int32)v);
    }

    //branch if equal
    private void OpBeq(Instruction instruction)
    {
        UInt32 i = instruction.ImmSe();
        UInt32 s = instruction.S();
        UInt32 t = instruction.T();

        if (Reg(s) == Reg(t))
        {
            Branch(i);
        }
    }

    //move from coprocessor 0
    private void OpMfc0(Instruction instruction)
    {
        UInt32 cpuR = instruction.T();
        UInt32 copR = instruction.D();

        UInt32 v = copR switch
        {
            12 => _sr,
            13 => _cause,
            14 => _epc,
            _ => throw new NotImplementedException($"Unhandled read from cop0 r{copR}")
        };
        //put the load in the delay slot
        _load = (cpuR, v);
    }

    //bitwise and
    private void OpAnd(Instruction instruction)
    {
        UInt32 d = instruction.D();
        UInt32 s = instruction.S();
        UInt32 t = instruction.T();

        UInt32 v = Reg(s) & Reg(t);
        SetReg(d, v);
    }

    //add and generate an exception on signed overflow
    private void OpAdd(Instruction instruction)
    {
        Int32 s = (Int32)Reg(instruction.S());
        Int32 t = (Int32)Reg(instruction.T());
        UInt32 d = instruction.D();

        try
        {
            Int32 v = checked(s + t);
            SetReg(d, (UInt32)v);
        }
        catch (OverflowException)
        {
            Exception(ExceptionOverflow);
        }
    }

    //branch if greater than zero
    private void OpBgtz(Instruction instruction)
    {
        UInt32 i = instruction.ImmSe();
        UInt32 s = instruction.S();

        Int32 v = (Int32)Reg(s);

        if (v > 0)
        {
            Branch(i);
        }
    }

    //branch if less than or equal to zero
    private void OpBlez(Instruction instruction)
    {
        UInt32 i = instruction.ImmSe();
        UInt32 s = instruction.S();

        Int32 v = (Int32)Reg(s);

        if (v <= 0)
        {
            Branch(i);
        }
    }

    //load byte unsigned
    private void OpLbu(Instruction instruction)
    {
        if ((_sr & 0x10000) != 0)
        {
            //cache is isolated, ignore load
            Console.WriteLine("Ignoring load while cache is isolated");
            return;
        }

        UInt32 i = instruction.ImmSe();
        UInt32 t = instruction.T();
        UInt32 s = instruction.S();

        UInt32 addr = unchecked(Reg(s) + i);
        byte v = Load8(addr);

        //put the load in the delay slot
        _load = (t, v);
    }

    //jump and link register
    private void OpJalr(Instruction instruction)
    {
        UInt32 d = instruction.D();
        UInt32 s = instruction.S();

        UInt32 ra = _nextPc;

        //store return address in d
        SetReg(d, ra);

        JumpTo(Reg(s));
    }

    //various branch instructions: BGEZ, BLTZ, BGEZAL, BLTZAL
    //bits 16 and 20 are used to figure out which one to use
    private void OpBxx(Instruction instruction)
    {
        UInt32 i = instruction.ImmSe();
        UInt32 s = instruction.S();

        UInt32 raw = instruction.Raw;

        UInt32 isBgez = (raw >> 16) & 1;
        bool isLink = ((raw >> 17) & 0xF) == 8;

        Int32 v = (Int32)Reg(s);

        //test "less than zero"
        UInt32 test = v < 0 ? 1u : 0u;

        //if the test is "greater than or equal to zero" we need
        //to negate the comparison above since ("a >= 0" <=> "!(a < 0)").
        //the xor takes care of that.
        test ^= isBgez;

        if (isLink)
        {
            UInt32 ra = _nextPc;
            //store return address in R31
            SetReg(31, ra);
        }

        if (test != 0)
        {
            Branch(i);
        }
    }

    //set if less than immediate (signed)
    private void OpSlti(Instruction instruction)
    {
        Int32 i = (Int32)instruction.ImmSe();
        UInt32 s = instruction.S();
        UInt32 t = instruction.T();

        UInt32 v = (Int32)Reg(s) < i ? 1u : 0u;
        SetReg(t, v);
    }

    //subtract unsigned
    private void OpSubu(Instruction instruction)
    {
        UInt32 s = instruction.S();
        UInt32 t = instruction.T();
        UInt32 d = instruction.D();

        UInt32 v = unchecked(Reg(s) - Reg(t));
        SetReg(d, v);
    }

    //shift right arithmetic
    private void OpSra(Instruction instruction)
    {
        UInt32 i = instruction.Shift();
        UInt32 t = instruction.T();
        UInt32 d = instruction.D();

        Int32 v = ((Int32)Reg(t)) >> (int)i;
        SetReg(d, (UInt32)v);
    }

    //divide (signed)
    private void OpDiv(Instruction instruction)
    {
        UInt32 s = instruction.S();
        UInt32 t = instruction.T();

        Int32 n = (Int32)Reg(s);
        Int32 d = (Int32)Reg(t);

        if (d == 0)
        {
            //division by zero, results are bogus
            _hi = (UInt32)n;
            if (n >= 0)
            {
                _lo = 0xffff_ffff;
            }
            else
            {
                _lo = 1;
            }
        }
        else if ((UInt32)n == 0x8000_0000 && d == -1)
        {
            //result is not representable in a 32bit signed integer
            _hi = 0;
            _lo = 0x8000_0000;
        }
        else
        {
            _hi = (UInt32)(n % d);
            _lo = (UInt32)(n / d);
        }
    }

    //move from LO
    private void OpMflo(Instruction instruction)
    {
        UInt32 d = instruction.D();
        UInt32 lo = _lo;
        SetReg(d, lo);
    }

    //shift right logical
    private void OpSrl(Instruction instruction)
    {
        UInt32 i = instruction.Shift();
        UInt32 t = instruction.T();
        UInt32 d = instruction.D();

        UInt32 v = Reg(t) >> (int)i;
        SetReg(d, v);
    }

    //set if less than immediate unsigned
    private void OpSltiu(Instruction instruction)
    {
        UInt32 i = instruction.ImmSe();
        UInt32 s = instruction.S();
        UInt32 t = instruction.T();

        UInt32 v = Reg(s) < i ? 1u : 0u;
        SetReg(t, v);
    }

    //divide unsigned
    private void OpDivu(Instruction instruction)
    {
        UInt32 s = instruction.S();
        UInt32 t = instruction.T();

        UInt32 n = Reg(s);
        UInt32 d = Reg(t);

        if (d == 0)
        {
            //division by zero, results are bogus
            _hi = n;
            _lo = 0xffffffff;
        }
        else
        {
            _hi = n % d;
            _lo = n / d;
        }
    }

    //move from HI
    private void OpMfhi(Instruction instruction)
    {
        UInt32 d = instruction.D();
        UInt32 hi = _hi;
        SetReg(d, hi);
    }

    //set on less than (signed)
    private void OpSlt(Instruction instruction)
    {
        UInt32 d = instruction.D();
        Int32 s = (Int32)Reg(instruction.S());
        Int32 t = (Int32)Reg(instruction.T());

        UInt32 v = s < t ? 1u : 0u;
        SetReg(d, v);
    }

    //trigger an exception
    private void Exception(UInt32 cause)
    {
        UInt32 handler = (_sr & (1 << 22)) != 0 ? 0xbfc00180u : 0x80000080u;

        UInt32 mode = _sr & 0x3f;
        _sr &= ~0x3fu;
        _sr |= (mode << 2) & 0x3f;

        _cause = cause << 2;
        _epc = _currentPc;

        if (_delaySlot)
        {
            _epc = unchecked(_epc - 4);
            _cause |= 1u << 31;
        }

        _pc = handler;
        _nextPc = unchecked(_pc + 4);
    }

    //system call
    private void OpSyscall()
    {
        Exception(ExceptionSysCall);
    }

    //move to LO
    private void OpMtlo(Instruction instruction)
    {
        UInt32 s = instruction.S();
        _lo = Reg(s);
    }

    //move to HI
    private void OpMthi(Instruction instruction)
    {
        UInt32 s = instruction.S();
        _hi = Reg(s);
    }

    //return from exception
    private void OpRfe(Instruction instruction)
    {
        if ((instruction.Raw & 0x3f) != 0b010000)
        {
            throw new NotImplementedException($"Invalid cop0 instruction: 0x{instruction.Raw:x8}");
        }

        UInt32 mode = _sr & 0x3f;
        _sr &= ~0x3fu;
        _sr |= mode >> 2;
    }

    //load halfword unsigned
    private void OpLhu(Instruction instruction)
    {
        if ((_sr & 0x10000) != 0)
        {
            //cache is isolated, ignore load
            Console.WriteLine("Ignoring load while cache is isolated");
            return;
        }

        UInt32 i = instruction.ImmSe();
        UInt32 t = instruction.T();
        UInt32 s = instruction.S();

        UInt32 addr = unchecked(Reg(s) + i);

        //address must be 16-bit aligned
        if (addr % 2 == 0)
        {
            UInt16 v = Load16(addr);
            //put the load in the delay slot
            _load = (t, v);
        }
        else
        {
            Exception(ExceptionLoadAddressError);
        }
    }

    //shift left logical variable
    private void OpSllv(Instruction instruction)
    {
        UInt32 d = instruction.D();
        UInt32 s = instruction.S();
        UInt32 t = instruction.T();

        //shift amount is truncated to 5 bits
        UInt32 v = Reg(t) << (int)(Reg(s) & 0x1f);
        SetReg(d, v);
    }

    //load halfword (signed)
    private void OpLh(Instruction instruction)
    {
        if ((_sr & 0x10000) != 0)
        {
            //cache is isolated, ignore load
            Console.WriteLine("Ignoring load while cache is isolated");
            return;
        }

        UInt32 i = instruction.ImmSe();
        UInt32 t = instruction.T();
        UInt32 s = instruction.S();

        UInt32 addr = unchecked(Reg(s) + i);

        //address must be 16-bit aligned
        if (addr % 2 == 0)
        {
            Int16 v = (Int16)Load16(addr);
            //put the load in the delay slot
            _load = (t, (UInt32)(Int32)v);
        }
        else
        {
            Exception(ExceptionLoadAddressError);
        }
    }

    //bitwise not or
    private void OpNor(Instruction instruction)
    {
        UInt32 d = instruction.D();
        UInt32 s = instruction.S();
        UInt32 t = instruction.T();

        UInt32 v = ~(Reg(s) | Reg(t));
        SetReg(d, v);
    }

    //shift right arithmetic variable
    private void OpSrav(Instruction instruction)
    {
        UInt32 d = instruction.D();
        UInt32 s = instruction.S();
        UInt32 t = instruction.T();

        //shift amount is truncated to 5 bits
        Int32 v = ((Int32)Reg(t)) >> (int)(Reg(s) & 0x1f);
        SetReg(d, (UInt32)v);
    }

    //shift right logical variable
    private void OpSrlv(Instruction instruction)
    {
        UInt32 d = instruction.D();
        UInt32 s = instruction.S();
        UInt32 t = instruction.T();

        //shift amount is truncated to 5 bits
        UInt32 v = Reg(t) >> (int)(Reg(s) & 0x1f);
        SetReg(d, v);
    }

    //multiply unsigned
    private void OpMultu(Instruction instruction)
    {
        UInt32 s = instruction.S();
        UInt32 t = instruction.T();

        UInt64 a = Reg(s);
        UInt64 b = Reg(t);

        UInt64 v = a * b;

        _hi = (UInt32)(v >> 32);
        _lo = (UInt32)v;
    }

    //bitwise exclusive or
    private void OpXor(Instruction instruction)
    {
        UInt32 d = instruction.D();
        UInt32 s = instruction.S();
        UInt32 t = instruction.T();

        UInt32 v = Reg(s) ^ Reg(t);
        SetReg(d, v);
    }

    //break
    private void OpBreak()
    {
        Exception(ExceptionBreak);
    }

    //multiply (signed)
    private void OpMult(Instruction instruction)
    {
        UInt32 s = instruction.S();
        UInt32 t = instruction.T();

        Int64 a = (Int32)Reg(s);
        Int64 b = (Int32)Reg(t);

        UInt64 v = (UInt64)(a * b);

        _hi = (UInt32)(v >> 32);
        _lo = (UInt32)v;
    }

    //subtract and check for signed overflow
    private void OpSub(Instruction instruction)
    {
        Int32 s = (Int32)Reg(instruction.S());
        Int32 t = (Int32)Reg(instruction.T());
        UInt32 d = instruction.D();

        try
        {
            Int32 v = checked(s - t);
            SetReg(d, (UInt32)v);
        }
        catch (OverflowException)
        {
            Exception(ExceptionOverflow);
        }
    }

    //bitwise exclusive or immediate
    private void OpXori(Instruction instruction)
    {
        UInt32 i = instruction.Imm();
        UInt32 t = instruction.T();
        UInt32 s = instruction.S();

        UInt32 v = Reg(s) ^ i;
        SetReg(t, v);
    }

    //coprocessor 1 opcode (does not exist on the PlayStation)
    private void OpCop1()
    {
        Exception(ExceptionCoprocessorError);
    }

    //coprocessor 2 opcode (GTE)
    private void OpCop2(Instruction instruction)
    {
        throw new NotImplementedException($"Unhandled GTE instruction: 0x{instruction.Raw:x8}");
    }

    //coprocessor 3 opcode (does not exist on the PlayStation)
    private void OpCop3()
    {
        Exception(ExceptionCoprocessorError);
    }

    //load word left (little-endian only implementation)
    private void OpLwl(Instruction instruction)
    {
        UInt32 i = instruction.ImmSe();
        UInt32 t = instruction.T();
        UInt32 s = instruction.S();

        UInt32 addr = unchecked(Reg(s) + i);

        //this instruction bypasses the load delay restriction:
        //this instruction will merge the new contents with the value currently being loaded if need be
        UInt32 curV = _outRegs[t];

        //load the aligned word containing the first addressed byte
        UInt32 alignedAddr = addr & ~3u;
        UInt32 alignedWord = Load32(alignedAddr);

        //depending on the address alignment we fetch the 1, 2, 3 or 4 most significant bytes
        //and put them in the target register
        UInt32 v = (addr & 3) switch
        {
            0 => (curV & 0x00ffffff) | (alignedWord << 24),
            1 => (curV & 0x0000ffff) | (alignedWord << 16),
            2 => (curV & 0x000000ff) | (alignedWord << 8),
            3 => (curV & 0x00000000) | (alignedWord << 0),
            _ => throw new UnreachableException()
        };

        //put the load in the delay slot
        _load = (t, v);
    }

    //load word right (little-endian only implementation)
    private void OpLwr(Instruction instruction)
    {
        UInt32 i = instruction.ImmSe();
        UInt32 t = instruction.T();
        UInt32 s = instruction.S();

        UInt32 addr = unchecked(Reg(s) + i);

        //this instruction bypasses the load delay restriction:
        //this instruction will merge the new contents with the value currently being loaded if need be
        UInt32 curV = _outRegs[t];

        //load the aligned word containing the first addressed byte
        UInt32 alignedAddr = addr & ~3u;
        UInt32 alignedWord = Load32(alignedAddr);

        //depending on the address alignment we fetch the 1, 2, 3 or 4 least significant bytes
        //and put them in the target register
        UInt32 v = (addr & 3) switch
        {
            0 => (curV & 0x00000000) | (alignedWord >> 0),
            1 => (curV & 0xff000000) | (alignedWord >> 8),
            2 => (curV & 0xffff0000) | (alignedWord >> 16),
            3 => (curV & 0xffffff00) | (alignedWord >> 24),
            _ => throw new UnreachableException()
        };

        //put the load in the delay slot
        _load = (t, v);
    }

    //store word left (little-endian only implementation)
    private void OpSwl(Instruction instruction)
    {
        UInt32 i = instruction.ImmSe();
        UInt32 t = instruction.T();
        UInt32 s = instruction.S();

        UInt32 addr = unchecked(Reg(s) + i);
        UInt32 v = Reg(t);

        UInt32 alignedAddr = addr & ~3u;

        //load the current value for the aligned word at the target address
        UInt32 curMem = Load32(alignedAddr);

        UInt32 mem = (addr & 3) switch
        {
            0 => (curMem & 0xffffff00) | (v >> 24),
            1 => (curMem & 0xffff0000) | (v >> 16),
            2 => (curMem & 0xff000000) | (v >> 8),
            3 => (curMem & 0x00000000) | (v >> 0),
            _ => throw new UnreachableException()
        };

        Store32(alignedAddr, mem);
    }

    //store word right (little-endian only implementation)
    private void OpSwr(Instruction instruction)
    {
        UInt32 i = instruction.ImmSe();
        UInt32 t = instruction.T();
        UInt32 s = instruction.S();

        UInt32 addr = unchecked(Reg(s) + i);
        UInt32 v = Reg(t);

        UInt32 alignedAddr = addr & ~3u;

        //load the current value for the aligned word at the target address
        UInt32 curMem = Load32(alignedAddr);

        UInt32 mem = (addr & 3) switch
        {
            0 => (curMem & 0x00000000) | (v << 0),
            1 => (curMem & 0x000000ff) | (v << 8),
            2 => (curMem & 0x0000ffff) | (v << 16),
            3 => (curMem & 0x00ffffff) | (v << 24),
            _ => throw new UnreachableException()
        };

        Store32(alignedAddr, mem);
    }

    //load word in coprocessor 0
    private void OpLwc0()
    {
        //not supported by this coprocessor
        Exception(ExceptionCoprocessorError);
    }

    //load word in coprocessor 1
    private void OpLwc1()
    {
        //not supported by this coprocessor
        Exception(ExceptionCoprocessorError);
    }

    //load word in coprocessor 2
    private void OpLwc2(Instruction instruction)
    {
        throw new NotImplementedException($"Unhandled GTE LWC: 0x{instruction.Raw:x8}");
    }

    //load word in coprocessor 3
    private void OpLwc3()
    {
        //not supported by this coprocessor
        Exception(ExceptionCoprocessorError);
    }

    //store word in coprocessor 0
    private void OpSwc0()
    {
        //not supported by this coprocessor
        Exception(ExceptionCoprocessorError);
    }

    //store word in coprocessor 1
    private void OpSwc1()
    {
        //not supported by this coprocessor
        Exception(ExceptionCoprocessorError);
    }

    //store word in coprocessor 2
    private void OpSwc2(Instruction instruction)
    {
        throw new NotImplementedException($"Unhandled GTE SWC: 0x{instruction.Raw:x8}");
    }

    //store word in coprocessor 3
    private void OpSwc3()
    {
        //not supported by this coprocessor
        Exception(ExceptionCoprocessorError);
    }

    //illegal instruction
    private void OpIllegal(Instruction instruction)
    {
        Console.WriteLine($"Illegal instruction 0x{instruction.Raw:x8}!");
        Exception(ExceptionIllegalInstruction);
    }
}

