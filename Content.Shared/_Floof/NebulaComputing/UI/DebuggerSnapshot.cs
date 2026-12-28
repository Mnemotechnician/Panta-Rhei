using Robust.Shared.Serialization;


namespace Content.Shared._Floof.NebulaComputing.UI;


/// <summary>
///     A snapshot dump of the computer's memory and CPU registers.
/// </summary>
[Serializable, NetSerializable]
public sealed class DebuggerSnapshot
{
    /// <summary>
    ///     Absolute address of the first memory cell in <see cref="Memory"/>.
    /// </summary>
    public uint Address;

    /// <summary>
    ///     Total size of the computer's RAM, in cells.
    /// </summary>
    public int TotalMemory;

    /// <summary>
    ///     Raw 32-bit contents of the memory cells starting at <see cref="Address"/>.
    /// </summary>
    public int[] Memory;

    /// <summary>
    ///     Raw 32-bit values of all registers, indexed by <see cref="VirtualCPU.CpuRegister"/>.
    /// </summary>
    public uint[] Registers;

    public DebuggerSnapshot(uint address, int totalMemory, int[] memory, uint[] registers)
    {
        Address = address;
        TotalMemory = totalMemory;
        Memory = memory;
        Registers = registers;
    }
}
