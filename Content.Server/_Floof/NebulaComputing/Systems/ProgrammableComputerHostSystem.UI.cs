using Content.Server._Floof.NebulaComputing.Components;
using Content.Shared._Floof.NebulaComputing.UI;
using Content.Shared._Floof.NebulaComputing.UI.Events;
using Content.Shared._Floof.NebulaComputing.UI.NetMessages;
using Content.Shared._Floof.NebulaComputing.VirtualCPU;
using Content.Shared.Popups;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using Robust.Server.Player;
using Robust.Shared.Network;
using Robust.Shared.Player;


namespace Content.Server._Floof.NebulaComputing.Systems;


public sealed partial class ProgrammableComputerHostSystem
{
    [Dependency] private readonly INetManager _netMan = default!;
    [Dependency] private readonly IPlayerManager _playerMan = default!;

    public static TimeSpan UiUpdateInterval = TimeSpan.FromMilliseconds(200);

    private void InitializeUI()
    {
        SubscribeLocalEvent<ProgrammableComputerHostComponent, ActivatableUIOpenAttemptEvent>(OnUIOpenAttempt);

        Subs.BuiEvents<ProgrammableComputerHostComponent>(ProgrammableComputerUiKey.Key,
        subs =>
        {
            subs.Event<PcActionRequest>(OnActionRequest);
            subs.Event<PcClearConsoleRequest>(OnClearConsoleRequest);
            subs.Event<PcDebuggerRequest>(OnDebuggerRequest);
        });

        _netMan.RegisterNetMessage<PcConsoleInputMessage>(OnConsoleInput, NetMessageAccept.Server);
    }

    private void UpdateUI(float frameTime)
    {
        var query = EntityQueryEnumerator<ProgrammableComputerHostComponent, UserInterfaceComponent>();

        while (query.MoveNext(out var ent, out var host, out var ui))
        {
            // Don't update consoles of unused computers, and don't update too often
            if (ui.Actors.Count == 0 || _timing.CurTime < host.NextBuiUpdate)
                continue;

            host.NextBuiUpdate = _timing.CurTime + UiUpdateInterval;

            var state = MakeUiState(host);
            _ui.SetUiState((ent, ui), ProgrammableComputerUiKey.Key, state);
        }

        query.Dispose();
    }

    private ProgrammableComputerBuiState MakeUiState(ProgrammableComputerHostComponent host, DebuggerSnapshot? debugger = null)
    {
        var executor = host.Cpu?.Comp.Executor;
        var isRunning = executor?.Halted == false && _executorThread.IsRunning(executor);

        var info = new ProgrammableComputerInfoState(
            host.Cpu?.Comp.InstructionRate ?? 0,
            host.Cpu?.Comp.StackSize ?? 0,
            host.Memory?.Comp.Capacity ?? 0,
            host.Storage?.Comp.Capacity ?? 0,
            host.ProgramLoaded,
            host.Cpu?.Comp.EntryPoint ?? 0,
            host.ProgramSize);

        return new(isRunning, host.IoProvider?.GetConsoleOutput() ?? new(0), info, debugger);
    }

    private void OnUIOpenAttempt(Entity<ProgrammableComputerHostComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (!TryOpenUI(args.User, ent, dryRun: true))
            args.Cancel();
    }

    private void OnActionRequest(Entity<ProgrammableComputerHostComponent> ent, ref PcActionRequest args)
    {
        if (ent.Comp.Cpu?.Comp is not { } cpu || cpu.Executor is not {} executor)
            return;

        switch (args.Act)
        {
            // Start does nothing if the CPU is already running
            case PcActionRequest.Action.Start:
                if (executor.Halted)
                    executor.Reset(cpu.EntryPoint);

                _executorThread.AddProcessedCpu(executor);
                break;

            case PcActionRequest.Action.Restart:
                executor.Reset(cpu.EntryPoint);
                _executorThread.AddProcessedCpu(executor);
                break;

            case PcActionRequest.Action.Reset:
                executor.Halted = true;
                _executorThread.RemoveProcessedCpu(executor);
                executor.Reset(cpu.EntryPoint);
                executor.Halted = true;

                break;
        }
    }

    private void OnClearConsoleRequest(Entity<ProgrammableComputerHostComponent> ent, ref PcClearConsoleRequest args)
    {
        ent.Comp.IoProvider?.ClearConsoleOutput();
        _ui.SetUiState(ent.Owner, ProgrammableComputerUiKey.Key, MakeUiState(ent.Comp));
    }

    private void OnConsoleInput(PcConsoleInputMessage msg)
    {
        if (!_playerMan.TryGetSessionByChannel(msg.MsgChannel, out var session) || session.AttachedEntity is not {} actor)
            return;

        if (GetEntity(msg.Computer) is not { Valid: true } computer)
            return;

        if (!TryComp<ProgrammableComputerHostComponent>(computer, out var host))
            return;

        // Only clients with this computer's UI open may write to its console.
        if (!_ui.IsUiOpen(computer, host.UiKey, actor))
            return;

        host.IoProvider?.WriteConsoleInput(msg.KeyCode);
    }

    private void OnDebuggerRequest(Entity<ProgrammableComputerHostComponent> ent, ref PcDebuggerRequest args)
    {
        var snapshotSize = Math.Clamp(args.Size, 8, PcDebuggerRequest.MaxSize);
        var snapshot = BuildDebuggerSnapshot(ent.Comp, args.Address, snapshotSize);
        _ui.SetUiState(ent.Owner, ProgrammableComputerUiKey.Key, MakeUiState(ent.Comp, snapshot));
    }

    /// <summary>
    ///     Builds a snapshot of the memory (starting at the given address) and registers.
    /// </summary>
    private static DebuggerSnapshot BuildDebuggerSnapshot(ProgrammableComputerHostComponent host, uint memoryAddress, uint memorySize)
    {
        var memory = host.MemoryData;
        var total = memory?.Length ?? 0;

        var cells = Array.Empty<int>();
        if (memory is not null && memoryAddress < (uint) memory.Length)
        {
            var count = (int) Math.Min(memorySize, (uint) memory.Length - memoryAddress);
            cells = new int[count];
            for (var i = 0; i < count; i++)
                cells[i] = memory[memoryAddress + (uint) i].Int32;
        }

        var registers = new uint[(int) CpuRegister.Count];
        if (host.Cpu?.Comp.Executor is { } executor)
        {
            for (var i = 0; i < registers.Length && i < executor.Registers.Length; i++)
                registers[i] = executor.Registers[i].UInt32;
        }

        return new(memoryAddress, total, cells, registers);
    }

    /// <summary>
    ///     Try to open programmable computer ui. If dryRun is true, only do the preparations needed to open a ui, but do not actually invoke the ui system.
    /// </summary>
    public bool TryOpenUI(EntityUid user, Entity<ProgrammableComputerHostComponent> computer, bool dryRun = false)
    {
        if (!TrySetUpComputer(computer, out var error))
        {
            _popup.PopupEntity(Loc.GetString(error, ("uid", computer)), computer, PopupType.Medium);
            return false;
        }

        return dryRun || _ui.TryOpenUi(computer.Owner, ProgrammableComputerUiKey.Key, user, false);
    }
}
