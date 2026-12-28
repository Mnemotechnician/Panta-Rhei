using Content.Shared._Floof.NebulaComputing.UI;
using Content.Shared._Floof.NebulaComputing.UI.Events;
using Robust.Client.UserInterface;


namespace Content.Client._Floof.NebulaComputing.UI;


public sealed class HardwareProgrammerBui : BoundUserInterface
{
    [ViewVariables] public HardwareProgrammerWindow? Window;

    public HardwareProgrammerBui(EntityUid owner, Enum uiKey) : base(owner, uiKey) { }

    protected override void Open()
    {
        base.Open();

        if (Window == null)
        {
            Window = this.CreateWindow<HardwareProgrammerWindow>();
            Window.OnCompileRequested += OnCompileRequested;
            Window.OnClearLogRequested += OnClearLogRequested;
        }

        Window.Open();
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        if (state is HardwareProgrammerBuiState programmerState)
            Window?.Populate(programmerState);
    }

    private void OnCompileRequested(string code, bool runAfterUpload) =>
        SendMessage(new ProgrammerCompileRequest { Code = code, RunAfterUpload = runAfterUpload });

    private void OnClearLogRequested() => SendMessage(new ProgrammerClearLogRequest());
}
