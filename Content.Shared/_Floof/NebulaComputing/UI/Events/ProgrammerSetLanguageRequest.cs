using Content.Shared._Floof.NebulaComputing.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;


namespace Content.Shared._Floof.NebulaComputing.UI.Events;


/// <summary>
///     Raised client->server to request a programmer to change its language.
/// </summary>
[Serializable, NetSerializable]
public sealed class ProgrammerSetLanguageRequest : BoundUserInterfaceMessage
{
    public ProtoId<ProgrammingLanguagePrototype> ProgrammingLanguage;
}
