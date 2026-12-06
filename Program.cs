namespace PS1Emu;

public class Program
{
    static void Main(string[] args)
    {
        var bios = Bios.Load("SCPH1001.BIN");
        var interconnect = new Interconnect(bios);
        var cpu = new CPU(interconnect);

        while (true)
        {
            cpu.RunNextInstruction();
        }
    }
}




