using Content.Shared._Floof.NebulaComputing.UI;
using Content.Shared._Floof.NebulaComputing.UI.Events;
using Content.Shared._Floof.NebulaComputing.UI.NetMessages;
using Robust.Client.UserInterface;
using Robust.Shared.Network;


namespace Content.Client._Floof.NebulaComputing.UI;


public sealed class ProgrammableComputerBui : BoundUserInterface
{
    [Dependency] private readonly INetManager _netMan = default!;

    [ViewVariables] public ProgrammableComputerWindow? Window;

    public ProgrammableComputerBui(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
        IoCManager.InjectDependencies(this);
    }

    protected override void Open()
    {
        base.Open();

        if (Window == null)
        {
            Window = this.CreateWindow<ProgrammableComputerWindow>();
            Window.OnAction += OnAction;
            Window.OnClearConsoleRequested += OnClearConsole;
            Window.OnDebuggerDumpRequested += OnDebuggerDump;
            Window.OnRawKeyInput += OnRawKeyInput;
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

    private void OnRawKeyInput(RawKeyStroke stroke)
    {
        _netMan.ClientSendMessage(new PcConsoleInputMessage(EntMan.GetNetEntity(Owner), stroke));
    }

    private void OnDebuggerDump(uint address, uint size) =>
        SendMessage(new PcDebuggerRequest { Address = address, Size = size });
}
