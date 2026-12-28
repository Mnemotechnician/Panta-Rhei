using System.Linq;
using Content.Server._Floof.NebulaComputing.Components;
using Content.Server._Floof.NebulaComputing.VirtualCPU.Assembly;
using Content.Server.GameTicking;
using Content.Shared._Floof.NebulaComputing.Prototypes;
using Content.Shared._Floof.NebulaComputing.UI;
using Content.Shared._Floof.NebulaComputing.UI.Events;
using Content.Shared.GameTicking;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.UserInterface;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;


namespace Content.Server._Floof.NebulaComputing.Systems;


public sealed partial class HardwareProgrammerSystem : EntitySystem
{
    [Dependency] private readonly SharedUserInterfaceSystem _ui = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedInteractionSystem _interaction = default!;
    [Dependency] private readonly IPrototypeManager _prototypes = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly ProgrammableComputerHostSystem _host = default!;

    private readonly VirtualCpuAsmCompilerThread _asmCompilerThread = new();

    public override void Initialize()
    {
        SubscribeLocalEvent<PostGameMapLoad>(OnGameStart);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnGameRestart);

        SubscribeLocalEvent<HardwareProgrammerComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<HardwareProgrammerComponent, ActivatableUIOpenAttemptEvent>(OnUIOpenAttempt);
        SubscribeLocalEvent<HardwareProgrammerComponent, BoundUserInterfaceCheckRangeEvent>(OnUiRangeCheck);

        Subs.BuiEvents<HardwareProgrammerComponent>(HardwareProgrammerUiKey.Key,
        subs =>
        {
            subs.Event<ProgrammerSetLanguageRequest>(OnLanguageRequest);
            subs.Event<ProgrammerCompileRequest>(OnCompileRequest);
            subs.Event<ProgrammerClearLogRequest>(OnClearLogRequest);
        });
    }

    public override void Update(float frameTime)
    {
        _asmCompilerThread.Update();
        UpdateProgrammerUi();
    }

    private void OnGameStart(PostGameMapLoad ev)
    {
        if (_asmCompilerThread.Running)
        {
            Log.Warning("Asm compiler thread is already running? Attempting to stop it.");
            _asmCompilerThread.Stop();
        }

        _asmCompilerThread.Start();
    }

    private void OnGameRestart(RoundRestartCleanupEvent ev)
    {
        _asmCompilerThread.Stop();
    }

    private void OnAfterInteract(Entity<HardwareProgrammerComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (!TryComp<ProgrammableComputerHostComponent>(target, out var host))
            return;

        if (!_host.TrySetUpComputer((target, host), out var error))
        {
            _popup.PopupEntity(Loc.GetString(error, ("uid", target)), target, args.User, PopupType.Medium);
            return;
        }

        ent.Comp.Target = target;
        args.Handled = true;

        if (!_ui.TryOpenUi(ent.Owner, HardwareProgrammerUiKey.Key, args.User))
            _popup.PopupEntity(Loc.GetString("hardware-programmer-error-cant-open"), ent, args.User, PopupType.Medium);
    }

    private void OnUIOpenAttempt(Entity<HardwareProgrammerComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (TryGetTarget(ent, out _))
            return;

        args.Cancel();
        if (!args.Silent)
            _popup.PopupEntity(Loc.GetString("hardware-programmer-error-no-target"), ent, args.User, PopupType.Medium);
    }

    private void OnUiRangeCheck(Entity<HardwareProgrammerComponent> ent, ref BoundUserInterfaceCheckRangeEvent args)
    {
        if (args.Result == BoundUserInterfaceRangeResult.Fail)
            return;

        if (!TryGetTarget(ent, out var target) || !_interaction.InRangeUnobstructed(args.Actor!, target.Owner))
        {
            args.Result = BoundUserInterfaceRangeResult.Fail;
            return;
        }

        args.Result = BoundUserInterfaceRangeResult.Pass;
    }

    private bool TryGetTarget(Entity<HardwareProgrammerComponent> ent, out Entity<ProgrammableComputerHostComponent> target)
    {
        target = default;
        if (ent.Comp.Target is not { } targetUid || TerminatingOrDeleted(targetUid))
            return false;

        if (!TryComp<ProgrammableComputerHostComponent>(targetUid, out var host))
            return false;

        if (!_host.TrySetUpComputer((targetUid, host), out _))
            return false;

        target = (targetUid, host);
        return true;
    }

    private void OnLanguageRequest(Entity<HardwareProgrammerComponent> ent, ref ProgrammerSetLanguageRequest args)
    {
        // May want to make checks here if we make it so that different programmers can do different languages
        ent.Comp.SelectedLanguage = args.ProgrammingLanguage;

        WriteLog(ent, $"[I] Language changed to {args.ProgrammingLanguage}.");
        if (ent.Comp.Code.Length > 10)
            WriteLog(ent, "[W] You've already entered some code. Keep in mind that the syntaxes of different languages are not compatible.");
    }

    private void OnCompileRequest(Entity<HardwareProgrammerComponent> ent, ref ProgrammerCompileRequest args)
    {
        ent.Comp.Code = args.Code;

        if (args.Code.Length == 0)
        {
            WriteLog(ent, "[E] Please enter some code before compiling.");
            return;
        }

        if (args.Code.Length > ent.Comp.MaxProgramLength)
        {
            WriteLog(ent, $"[E] Input code is too long (max: {ent.Comp.MaxProgramLength} chars)!");
            return;
        }

        if (!_prototypes.TryIndex(ent.Comp.SelectedLanguage, out var language))
        {
            WriteLog(ent, $"[E] Unknown programming language: {ent.Comp.SelectedLanguage}");
            return;
        }

        if (!TryGetTarget(ent, out var target))
        {
            WriteLog(ent, "[E] No computer is connected to this programmer. Use it on a computer first.");
            return;
        }

        ent.Comp.IsCompiling = true;
        var runAfterUpload = args.RunAfterUpload;
        WriteLog(ent, $"[I] Compiling... {args.Code.Length} chars. {(runAfterUpload ? "Will run the code afterwards." : "")}");

        var compiler = language.Compiler.New(); // Need to make a new instance cause they are shared here
        _asmCompilerThread.EnqueueJob(ent.Owner, args.Code, compiler, job =>
        {
            ent.Comp.IsCompiling = false;
            if (TerminatingOrDeleted(ent))
                return;

            // This should be resumed on the game thread, so this is fine
            if (job.Result is not { } result)
            {
                WriteLog(ent, "[E] Compilation failed (unknown error)");
                return;
            }

            if (!result.Success || result.Code is null)
            {
                WriteLog(ent, "[E] Compilation failed:");
                foreach (var error in job.Compiler.Errors ?? [])
                    WriteLog(ent, $"[E] {error}");
                return;
            }

            WriteLog(ent, "[I] Compilation successful!");

            if (!TryGetTarget(ent, out var currentTarget) || currentTarget.Owner != target.Owner)
            {
                WriteLog(ent, "[E] The connected computer is no longer available. Program was not uploaded.");
                return;
            }

            if (!_host.TryLoadProgram(currentTarget, result.Code, result.EntryPoint, out var loadError))
            {
                WriteLog(ent, $"[E] Failed to upload the program: {loadError}");
                return;
            }

            WriteLog(ent, $"[I] Program uploaded ({result.Code.Length} cells).");

            if (runAfterUpload)
            {
                if (_host.TryStartProgram(currentTarget))
                    WriteLog(ent, "[I] Program started.");
                else
                    WriteLog(ent, "[E] Failed to start the program: the computer has no CPU.");
            }
        });
    }

    private void OnClearLogRequest(Entity<HardwareProgrammerComponent> ent, ref ProgrammerClearLogRequest args)
    {
        ent.Comp.Log.Clear();
    }

    private void UpdateProgrammerUi()
    {
        var query = EntityQueryEnumerator<HardwareProgrammerComponent, UserInterfaceComponent>();

        while (query.MoveNext(out var uid, out var programmer, out var ui))
        {
            if (ui.Actors.Count == 0 || !programmer.UiUpdateInterval.TryUpdate(_timing))
                continue;

            var hasTarget = programmer.Target is { } target && !TerminatingOrDeleted(target) && HasComp<ProgrammableComputerHostComponent>(target);
            var state = new HardwareProgrammerBuiState(
                programmer.SelectedLanguage,
                programmer.Code,
                programmer.IsCompiling,
                hasTarget,
                programmer.Log.ToList());

            _ui.SetUiState((uid, ui), HardwareProgrammerUiKey.Key, state);
        }

        query.Dispose();
    }

    public void WriteLog(Entity<HardwareProgrammerComponent> ent, string data)
    {
        ent.Comp.Log.Add(data);

        while (ent.Comp.Log.Count > ent.Comp.MaxLogLines)
            ent.Comp.Log.RemoveAt(0);
    }
}
