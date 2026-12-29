using Content.Server._Floof.NebulaComputing.Components;
using Content.Server.Power.EntitySystems;
using Content.Shared.Power;
using Content.Shared.Power.Components;

namespace Content.Server._Floof.NebulaComputing.Systems;

public sealed partial class ProgrammableComputerHostSystem
{
    private void InitializePower()
    {
        SubscribeLocalEvent<ProgrammableComputerHostComponent, PowerChangedEvent>(OnPowerChanged);
    }

    private void OnPowerChanged(Entity<ProgrammableComputerHostComponent> ent, ref PowerChangedEvent args)
    {
        if (args.Powered)
            return;

        // Reset the executor
        if (ent.Comp.Cpu?.Comp.Executor is {} executor)
        {
            _executorThread.RemoveProcessedCpu(executor);
            executor.Reset(0);
            executor.Halted = true;
        }

        // RAM is currently unaffected because there's no way to write programs to the disk.
        // if (ent.Comp.Memory?.Comp?.RandomAccessData is { } memory)
        //     Nullify(memory);
    }

    /// <summary>
    ///     Checks if the computer can perform any work. Doesn't check if it's set up.
    /// </summary>
    public bool CanComputerWork(Entity<ProgrammableComputerHostComponent> ent)
    {
        if (!this.IsPowered(ent, EntityManager)
            && (!TryComp<BatteryComponent>(ent, out var battery) || battery.CurrentCharge < 10))
            return false;

        return this.IsPowered(ent, EntityManager);
    }
}
