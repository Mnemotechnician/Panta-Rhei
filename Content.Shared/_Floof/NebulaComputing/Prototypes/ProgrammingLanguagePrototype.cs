using Content.Shared._Floof.NebulaComputing.Compilers;
using Content.Shared.Guidebook;
using Robust.Shared.Prototypes;


namespace Content.Shared._Floof.NebulaComputing.Prototypes;


/// <summary>
///     Describes a programming language supported by the hardware programmer.
/// </summary>
[Prototype]
public sealed partial class ProgrammingLanguagePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField]
    public LocId? Description;

    [DataField]
    public ProtoId<GuideEntryPrototype>? GuidebookEntry;

    /// <summary>
    ///     The compiler instance used for this language. This field is always null on the client side.
    /// </summary>
    [DataField(required: true, serverOnly: true)]
    public CompilerBase Compiler = null!;
}
