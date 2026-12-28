using Content.Shared._Floof.NebulaComputing.Prototypes;
using Content.Shared._Floof.NebulaComputing.UI;
using Content.Shared._Floof.NebulaComputing.UI.Events;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;


namespace Content.Client._Floof.NebulaComputing.UI;


public sealed class HardwareProgrammerBui : BoundUserInterface
{
    [ViewVariables] public HardwareProgrammerWindow? Window;

    public HardwareProgrammerBui(EntityUid owner, Enum uiKey) : base(owner, uiKey) { }

    protected override void Open()
    {
        base.Open();

        // In tools mode we want to support xaml hotreload, but in release we want to keep the window alive so that it preserves the user's layout and stuff.
        #if TOOLS
        Window?.Close();
        Window = null;
        #endif

        if (Window == null)
        {
            Window = this.CreateWindow<HardwareProgrammerWindow>();
            Window.OnRequestSetLanguage += OnSetLanguageRequested;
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

    private void OnSetLanguageRequested(ProtoId<ProgrammingLanguagePrototype> prototype) =>
        SendMessage(new ProgrammerSetLanguageRequest { ProgrammingLanguage = prototype });

    private void OnCompileRequested(string code, bool runAfterUpload) =>
        SendMessage(new ProgrammerCompileRequest { Code = code, RunAfterUpload = runAfterUpload });

    private void OnClearLogRequested() => SendMessage(new ProgrammerClearLogRequest());
}
