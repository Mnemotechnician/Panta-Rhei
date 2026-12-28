using Content.Shared._Floof.NebulaComputing.Util;
using Robust.Shared.Serialization;


namespace Content.Shared._Floof.NebulaComputing.UI;


[Serializable, NetSerializable]
public sealed class ProgrammableComputerBuiState : BoundUserInterfaceState
{
    public const int MaxOutputChars = 60 * 40, MaxInputKeyCodes = 100;

    public bool IsRunning;
    public CircularQueue<char> ConsoleOutput;

    public ProgrammableComputerBuiState(bool isRunning, CircularQueue<char> consoleOutput)
    {
        IsRunning = isRunning;
        ConsoleOutput = consoleOutput;
    }
}
