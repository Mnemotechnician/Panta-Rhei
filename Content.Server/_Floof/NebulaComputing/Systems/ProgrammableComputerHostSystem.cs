using System.Diagnostics.CodeAnalysis;
using Content.Server._Floof.NebulaComputing.Components;
using Content.Server._Floof.NebulaComputing.VirtualCPU;
using Content.Server._Floof.NebulaComputing.VirtualCPU.Cpu;
using Content.Server.GameTicking;
using Content.Shared.GameTicking;
using Content.Shared.Popups;
using Content.Shared.Power;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Utility;


namespace Content.Server._Floof.NebulaComputing.Systems;


public sealed partial class ProgrammableComputerHostSystem : EntitySystem
{
    [Dependency] private readonly AppearanceSystem _appearance = default!;
    [Dependency] private readonly SharedUserInterfaceSystem _ui = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedContainerSystem _container = default!;

    private readonly VirtualCpuExecutorThread _executorThread = new();

    public override void Initialize()
    {
        SubscribeLocalEvent<PostGameMapLoad>(OnGameStart);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnGameRestart);

        SubscribeLocalEvent<CpuComponent, ComponentShutdown>(OnCPUShuttingDown);
        SubscribeLocalEvent<CpuComponent, EntGotRemovedFromContainerMessage>(OnCPURemoved);
        SubscribeLocalEvent<ProgrammableComputerHostComponent, PowerChangedEvent>(OnPowerChanged);

        InitializePortsHandling();
        InitializeUI();
    }

    public override void Update(float frameTime)
    {
        UpdatePorts(frameTime);
        UpdateUI(frameTime);
    }

    private void OnGameStart(PostGameMapLoad ev)
    {
        if (_executorThread.Running)
        {
            Log.Warning("Executor thread is already running? Attempting to stop it.");
            _executorThread.Stop();
        }

        _executorThread.Start();
    }

    private void OnGameRestart(RoundRestartCleanupEvent ev)
    {
        _executorThread.Stop();
    }

    private void OnCPUShuttingDown(Entity<CpuComponent> ent, ref ComponentShutdown args)
    {
        // This should ideally never happen
        if (ent.Comp.Executor is { } executor)
            _executorThread.RemoveProcessedCpu(executor);
    }

    private void OnCPURemoved(Entity<CpuComponent> ent, ref EntGotRemovedFromContainerMessage args)
    {
        if (ent.Comp.Executor is { } executor)
            _executorThread.RemoveProcessedCpu(executor);
    }

    private void OnPowerChanged(Entity<ProgrammableComputerHostComponent> ent, ref PowerChangedEvent args)
    {
        if (args.Powered)
            return;

        // Reset the executor
        if (ent.Comp.Cpu?.Comp.Executor is {} executor)
            _executorThread.RemoveProcessedCpu(executor);

        // RAM is currently unaffected because there's no way to write programs to the disk.
        // if (ent.Comp.Memory?.Comp?.RandomAccessData is { } memory)
        //     Nullify(memory);
    }

    /// <summary>
    ///     Tries to set up the computer memory and other things.
    /// </summary>
    /// <param name="ent"></param>
    /// <param name="error"></param>
    /// <param name="resetNonPersistent">Whether to reset non-persistent memory (even if it's already set up).</param>
    /// <param name="resetPersistent">Whether to reset persistent memory (even if it's already set up).</param>
    public bool TrySetUpComputer(
        Entity<ProgrammableComputerHostComponent> ent,
        [NotNullWhen(false)] out string? error,
        bool resetNonPersistent = false,
        bool resetPersistent = false)
    {
        // Note: the misleading name is caused by the fact that initially computers used ItemSlots to store components
        // It's been changed because turns out the construction system doesn't support them. It may change in the future.
        bool TryGetContainerSlot(string name, [NotNullWhen(true)] out EntityUid? result)
        {
            result = null;
            if (!_container.TryGetContainer(ent, name, out var maybeSlot))
                return false;

            result = maybeSlot.ContainedEntities.FirstOrNull();
            return result is not null;
        }

        // Step 1. Resolve the CPU specs
        if (TryComp<CpuComponent>(ent, out var builtInCPU))
        {
            ent.Comp.Cpu = (ent.Owner, builtInCPU);
        }
        else
        {
            if (!TryGetContainerSlot(ProgrammableComputerHostComponent.CpuContainerName, out var externalCPUEnt))
            {
                error = "programmable-computer-error-no-cpu";
                return false;
            }

            if (!TryComp<CpuComponent>(externalCPUEnt, out var externalCPU))
            {
                error = "programmable-computer-error-bad-cpu";
                return false;
            }

            ent.Comp.Cpu = (externalCPUEnt.Value, externalCPU);
        }

        // Step 2. Resolve the memory specs
        if (TryComp<MemoryComponent>(ent, out var builtInMemory) && builtInMemory.Kind.HasFlag(MemoryType.RandomAccess))
            ent.Comp.Memory = (ent.Owner, builtInMemory);
        else
        {
            if (!TryGetContainerSlot(ProgrammableComputerHostComponent.MemoryContainerName, out var externalMemoryEnt))
            {
                error = "programmable-computer-error-no-memory";
                return false;
            }

            // Praying an hoping the ItemSlots whitelist will prevent this from ever throwing an exception
            ent.Comp.Memory = (externalMemoryEnt.Value, Comp<MemoryComponent>(externalMemoryEnt.Value));
        }

        // Step 3. Resolve the storage specs
        if (TryComp<MemoryComponent>(ent, out var builtInStorage) && builtInStorage.Kind.HasFlag(MemoryType.Persistent))
            ent.Comp.Storage = (ent.Owner, builtInStorage);
        else
        {
            if (!TryGetContainerSlot(ProgrammableComputerHostComponent.StorageContainerName, out var externalStorageEnt))
            {
                error = "programmable-computer-error-no-storage";
                return false;
            }

            // See above
            ent.Comp.Storage = (externalStorageEnt.Value, Comp<MemoryComponent>(externalStorageEnt.Value));
        }

        // Step 4. Reset the memory if requested or necessary
        ref CpuMemoryCell[]?
            memory = ref ent.Comp.Memory.Value.Comp.RandomAccessData,
            storage = ref ent.Comp.Storage.Value.Comp.PersistentData;

        ref var executor = ref ent.Comp.Cpu.Value.Comp.Executor;
        var firstRun = !ent.Comp.SetupDone;

        if (resetNonPersistent || firstRun || memory is null)
        {
            memory = new CpuMemoryCell[ent.Comp.Memory.Value.Comp.Capacity];
            ent.Comp.ProgramLoaded = false;
            ent.Comp.ProgramSize = 0;
        }

        ent.Comp.IoProvider ??= new VirtualCpuEcsIoProvider(ent, this, _timing);

        if (executor is null || resetNonPersistent)
        {
            if (executor is {} oldExecutor)
                _executorThread.RemoveProcessedCpu(oldExecutor);

            firstRun = true;
            executor = new(
                new VirtualCpuEcsDataProvider(ent.Comp),
                ent.Comp.IoProvider);
            var stackSize = Math.Min(ent.Comp.Cpu.Value.Comp.StackSize, ent.Comp.Memory.Value.Comp.Capacity);
            executor.StackSize = (uint) stackSize;
            executor.StackBeginAddr = (uint) (ent.Comp.Memory.Value.Comp.Capacity - stackSize);
            executor.Halted = true;
            executor.InstructionRate = ent.Comp.Cpu.Value.Comp.InstructionRate;
            executor.ErrorHandler += (code, pos) =>
            {
                WriteLog(ent, $"[E] CPU encountered error: {code} @ 0x{pos:x8}");
            };

            _executorThread.AddProcessedCpu(executor);
        }

        if (resetPersistent || firstRun || storage is null)
            storage = new CpuMemoryCell[ent.Comp.Storage.Value.Comp.Capacity];

        SetupPorts(ent);

        ent.Comp.SetupDone = true;
        error = null;
        return true;
    }

    /// <summary>
    ///     Loads a compiled program into the computer's RAM and points the CPU at its entry point.
    ///     The CPU is left halted; use <see cref="TryStartProgram"/> to run the program.
    /// </summary>
    public bool TryLoadProgram(
        Entity<ProgrammableComputerHostComponent> ent,
        int[] code,
        uint entryPoint,
        out string? error)
    {
        if (ent.Comp.MemoryData is not { } memory)
        {
            error = "the computer has no memory";
            return false;
        }

        if (ent.Comp.Cpu?.Comp is not { } cpu || cpu.Executor is not { } executor)
        {
            error = "the computer has no CPU";
            return false;
        }

        if (code.Length > memory.Length)
        {
            error = $"the program is too large to fit in memory ({code.Length} cells, max {memory.Length})";
            return false;
        }

        MemCopy(memory, 0, code, 0);

        executor.Halted = true;
        _executorThread.RemoveProcessedCpu(executor);
        executor.Reset(entryPoint);
        executor.Halted = true;
        cpu.EntryPoint = entryPoint;
        ent.Comp.ProgramLoaded = true;
        ent.Comp.ProgramSize = code.Length;

        error = null;
        return true;
    }

    /// <summary>
    ///     Resumes execution of the currently loaded program on the computer.
    /// </summary>
    public bool TryStartProgram(Entity<ProgrammableComputerHostComponent> ent)
    {
        if (ent.Comp.Cpu?.Comp is not { } cpu || cpu.Executor is not { } executor)
            return false;

        if (executor.Halted)
            executor.Reset(cpu.EntryPoint);

        _executorThread.AddProcessedCpu(executor);
        return true;
    }

    private static void MemCopy(CpuMemoryCell[] dst, int dstOffset, int[] src, int srcOffset)
    {
        var num = Math.Min(dst.Length - dstOffset, src.Length - srcOffset);
        // Fast memcopy when? C# doesn't allow it due to array type mismatch
        // Would need to do a reinterpret cast or something similarly unsafe, or change the compiler to use CPUMemoryCell
        for (var i = 0; i < num; ++i)
            dst[dstOffset + i].Int32 = src[srcOffset + i];
    }

    /// <summary>
    ///     Overwrites the array with zeros.
    /// </summary>
    public static void Nullify(CpuMemoryCell[] arr)
    {
        for (var i = 0; i < arr.Length; ++i)
            arr[i] = CpuMemoryCell.Zero;
    }

    public void WriteLog(Entity<ProgrammableComputerHostComponent> ent, string data, bool trailingNewline = true)
    {
        if (ent.Comp.IoProvider is not { } provider)
            return;

        if (trailingNewline)
            data += '\n';

        provider.WriteConsoleOutput(data);
    }
}
