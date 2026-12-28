namespace Content.Server._Floof.NebulaComputing.Components;


// ReSharper disable once InconsistentNaming
/// <summary>
///     The CPU of a programmable computer.
/// </summary>
[RegisterComponent]
public sealed partial class CpuComponent : Component
{
    [DataField(required: true)]
    public int InstructionRate;

    /// <summary>
    ///     The size of the stack, in memory cells. The stack is allocated at the end of RAM.
    /// </summary>
    [DataField]
    public int StackSize = 1000;

    [NonSerialized]
    public uint EntryPoint;

    [NonSerialized]
    public VirtualCPU.Cpu.VirtualCPU? Executor;
}
