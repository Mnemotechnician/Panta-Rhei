using Content.Server._Floof.NebulaComputing.Systems;
using Content.Server._Floof.NebulaComputing.VirtualCPU;
using Content.Server._Floof.NebulaComputing.VirtualCPU.Cpu;
using Content.Shared._Floof.NebulaComputing.UI;
using Content.Shared._Floof.NebulaComputing.Util;
using Robust.Shared.GameStates;


namespace Content.Server._Floof.NebulaComputing.Components;


[RegisterComponent, Access(typeof(ProgrammableComputerHostSystem), typeof(VirtualCPUIOProvider), Other = AccessPermissions.Read)]
public sealed partial class ProgrammableComputerHostComponent : Component
{
    public const string CpuContainerName = "cpu", MemoryContainerName = "memory", StorageContainerName = "storage";

    // References for easier future usage
    [NonSerialized, ViewVariables]
    public bool SetupDone;

    [NonSerialized, ViewVariables]
    public int OutputPorts, InputPorts;

    [NonSerialized, ViewVariables]
    public Entity<CpuComponent>? Cpu;

    [NonSerialized, ViewVariables]
    public Entity<MemoryComponent>? Memory, Storage;

    [NonSerialized, ViewVariables]
    public VirtualCpuEcsIoProvider? IoProvider;

    /// <summary>
    ///     Whether a program has been uploaded into RAM.
    /// </summary>
    [NonSerialized, ViewVariables]
    public bool ProgramLoaded;

    /// <summary>
    ///     Size of the loaded program, in memory cells.
    /// </summary>
    [NonSerialized, ViewVariables]
    public int ProgramSize;

    // Shorthands
    [ViewVariables]
    public CpuMemoryCell[]? MemoryData => Memory?.Comp.RandomAccessData;

    [ViewVariables]
    public CpuMemoryCell[]? StorageData => Storage?.Comp.PersistentData;

    #region UI

    [DataField]
    public TimeSpan NextBuiUpdate = TimeSpan.Zero;

    [DataField]
    public Enum UiKey = ProgrammableComputerUiKey.Key;

    #endregion
}
