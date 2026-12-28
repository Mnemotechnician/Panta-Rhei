using Content.Shared._Floof.NebulaComputing.UI;
using Content.Shared._Floof.NebulaComputing.UI.Events;
using Robust.Client.UserInterface;


namespace Content.Client._Floof.NebulaComputing.UI;


public sealed class ProgrammableComputerBui : BoundUserInterface
{
    [ViewVariables] public ProgrammableComputerWindow? Window;

    public ProgrammableComputerBui(EntityUid owner, Enum uiKey) : base(owner, uiKey) { }

    protected override void Open()
    {
        base.Open();

        if (Window == null)
        {
            Window = this.CreateWindow<ProgrammableComputerWindow>();
            Window.OnAction += OnAction;
            Window.OnClearConsoleRequested += OnClearConsole;
            Window.OnDebuggerDumpRequested += OnDebuggerDump;
        }

        Window.Open();
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        if (state is not ProgrammableComputerBuiState pcState || Window is null)
            return;

        Window.Populate(pcState);
        Window.Console.Populate(pcState);
        Window.Info.Populate(pcState.Info);

        if (pcState.Debugger is { } debugger)
            Window.Debugger.PopulateDebugger(debugger);
    }

    private void OnAction(PcActionRequest.Action action) => SendMessage(new PcActionRequest { Act = action });

    private void OnClearConsole() => SendMessage(new PcClearConsoleRequest());

    private void OnDebuggerDump(uint address, uint size) =>
        SendMessage(new PcDebuggerRequest { Address = address, Size = size });
}
