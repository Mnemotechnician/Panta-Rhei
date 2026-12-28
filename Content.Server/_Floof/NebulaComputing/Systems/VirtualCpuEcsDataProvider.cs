using Content.Server._Floof.NebulaComputing.Components;
using Content.Server._Floof.NebulaComputing.VirtualCPU.Cpu;


namespace Content.Server._Floof.NebulaComputing.Systems;


public sealed class VirtualCpuEcsDataProvider(ProgrammableComputerHostComponent comp) : VirtualCPUDataProvider
{
    public ProgrammableComputerHostComponent Component => comp;
    public CpuMemoryCell[]? Memory => Component.MemoryData;

    public override CpuMemoryCell GetValue(uint address)
    {
        if (Memory is not {} mem || address >= mem.Length)
            throw new CpuExecutionException(CpuErrorCode.SegmentationFault);

        return mem[address];
    }

    public override void SetValue(uint address, CpuMemoryCell value)
    {
        if (Memory is not {} mem || address >= mem.Length)
            throw new CpuExecutionException(CpuErrorCode.SegmentationFault);

        mem[address] = value;
    }
}
