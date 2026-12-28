namespace Content.Server._Floof.NebulaComputing.VirtualCPU.Cpu;


/// <summary>
///     Specification of all CPU register names supported by the virtual CPU. May want to make it CPU-specific later?
/// </summary>
public enum CpuRegister : byte
{
    /// Does not exist.
    Null = 0,

    /// General-purpose registers
    Rax = 1,
    Rbx = 2,
    Rcx = 3,
    Rdx = 4,

    /// Instruction pointer
    Rip = 5,

    /// Stack pointer
    Rsp = 6,
    /// Stack frame
    Rbp = 7,
    /// Stack start and size
    Rss = 8,
    Rsz = 9,

    /// Source and destination registers
    Rdst = 10,
    Rsrc = 11,

    /// Comparison flags
    Rflags = 12,

    /// Total number of supported registers.
    Count = Rflags + 1
}

public static class RegisterHelpers
{
    public static bool TryParse(string name, out CpuRegister ret)
    {
        if (name.Length == 0 || char.ToLower(name[0]) != 'r' || !Enum.TryParse(name, true, out ret))
        {
            ret = CpuRegister.Null;
            return false;
        }

        return true;
    }
}
