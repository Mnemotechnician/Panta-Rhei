using Content.Shared._Floof.NebulaComputing.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;


namespace Content.Shared._Floof.NebulaComputing.UI;


[Serializable, NetSerializable]
public sealed class HardwareProgrammerBuiState : BoundUserInterfaceState
{
    public ProtoId<ProgrammingLanguagePrototype> Language;
    public string Code;
    public bool IsCompiling;
    public bool HasTarget;
    public List<string> Log;

    public HardwareProgrammerBuiState(
        ProtoId<ProgrammingLanguagePrototype> language,
        string code,
        bool isCompiling,
        bool hasTarget,
        List<string> log)
    {
        Language = language;
        Code = code;
        IsCompiling = isCompiling;
        HasTarget = hasTarget;
        Log = log;
    }
}
