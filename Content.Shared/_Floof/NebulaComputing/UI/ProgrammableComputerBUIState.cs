using Content.Shared._Floof.NebulaComputing.Util;
using Robust.Shared.Serialization;


namespace Content.Shared._Floof.NebulaComputing.UI;


[Serializable, NetSerializable]
public sealed class ProgrammableComputerBuiState : BoundUserInterfaceState
{
    public const int MaxOutputChars = 60 * 40, MaxInputKeyCodes = 100;

    public bool IsRunning;
    public CircularQueue<char> ConsoleOutput;

    public ProgrammableComputerInfoState Info;

    /// <summary>
    ///     Non-null only in states sent directly in response to a debugger request. Periodic state updates
    ///     leave this null so the debugger tab keeps showing the last requested dump.
    /// </summary>
    public DebuggerSnapshot? Debugger;

    public ProgrammableComputerBuiState(
        bool isRunning,
        CircularQueue<char> consoleOutput,
        ProgrammableComputerInfoState info,
        DebuggerSnapshot? debugger = null)
    {
        IsRunning = isRunning;
        ConsoleOutput = consoleOutput;
        Info = info;
        Debugger = debugger;
    }
}
