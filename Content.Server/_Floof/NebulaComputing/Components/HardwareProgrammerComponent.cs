using Content.Server._Floof.NebulaComputing.Systems;
using Content.Shared._Floof.NebulaComputing.Prototypes;
using Content.Shared._Floof.Util;
using Robust.Shared.Prototypes;


namespace Content.Server._Floof.NebulaComputing.Components;


/// <summary>
///     A handheld tool used to write and upload programs into programmable computers.
/// </summary>
[RegisterComponent, Access(typeof(HardwareProgrammerSystem), Other = AccessPermissions.Read)]
public sealed partial class HardwareProgrammerComponent : Component
{
    /// <summary>
    ///     Currently selected programming language.
    /// </summary>
    [DataField]
    public ProtoId<ProgrammingLanguagePrototype> SelectedLanguage = "NCAsm";

    /// <summary>
    ///     The code currently stored in the programmer's editor.
    /// </summary>
    [DataField]
    public string Code = string.Empty;

    /// <summary>
    ///     Maximum length of source code accepted for compilation.
    /// </summary>
    [DataField]
    public int MaxProgramLength = 100000;

    /// <summary>
    ///     Maximum number of lines kept in the compilation log.
    /// </summary>
    [DataField]
    public int MaxLogLines = 200;

    /// <summary>
    ///     How often the programmer UI state is sent to clients.
    /// </summary>
    [DataField]
    public Ticker UiUpdateInterval = new(TimeSpan.FromMilliseconds(200));

    /// <summary>
    ///     The computer this programmer is currently connected to, if any.
    /// </summary>
    [NonSerialized, ViewVariables]
    public EntityUid? Target;

    [NonSerialized, ViewVariables]
    public bool IsCompiling;

    [NonSerialized, ViewVariables]
    public List<string> Log = new();
}
