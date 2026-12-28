using Robust.Shared.Serialization;


namespace Content.Shared._Floof.NebulaComputing.UI;


/// <summary>
///     Hardware and program info shown on the computer's info tab.
/// </summary>
[Serializable, NetSerializable]
public sealed class ProgrammableComputerInfoState
{
    public int InstructionRate;
    public int StackSize;
    public int MemoryCapacity;
    public int StorageCapacity;
    public bool ProgramLoaded;
    public uint ProgramEntryPoint;
    public int ProgramSize;

    public ProgrammableComputerInfoState(
        int instructionRate,
        int stackSize,
        int memoryCapacity,
        int storageCapacity,
        bool programLoaded,
        uint programEntryPoint,
        int programSize)
    {
        InstructionRate = instructionRate;
        StackSize = stackSize;
        MemoryCapacity = memoryCapacity;
        StorageCapacity = storageCapacity;
        ProgramLoaded = programLoaded;
        ProgramEntryPoint = programEntryPoint;
        ProgramSize = programSize;
    }
}
