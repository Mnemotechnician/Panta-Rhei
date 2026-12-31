using Content.Server._Floof.NebulaComputing.Components;
using Content.Server._Floof.NebulaComputing.VirtualCPU;
using Content.Server._Floof.NebulaComputing.VirtualCPU.Cpu;
using Content.Shared._Floof.NebulaComputing.UI;
using Content.Shared._Floof.NebulaComputing.Util;
using Robust.Shared.Random;
using Robust.Shared.Timing;


namespace Content.Server._Floof.NebulaComputing.Systems;

/// <summary>
///     Provides a bridge between a virutal CPU I/O and the entity-component system.
///     Instances of this class must not be shared.
/// </summary>
/// <remarks>Callers might want to call SetSeed after creating an instance in case a random-based program is running.</remarks>
[Serializable]
public sealed class VirtualCpuEcsIoProvider(
    Entity<ProgrammableComputerHostComponent> ent,
    ProgrammableComputerHostSystem system,
    IGameTiming timing,
    IRobustRandom random
) : VirtualCPUIOProvider
{
    /// <summary>How many inputs a port can queue up before they start overwriting each other.</summary>
    /// <remarks>This is very unrealistic, but it's a necessary sacrifice because CPUs aren't updated on each game tick.</remarks>
    public const int PortQueueSize = 16;

    [ViewVariables]
    private CharCircularQueue _consoleOutput = new(ProgrammableComputerBuiState.MaxOutputChars);
    [ViewVariables]
    private IntCircularQueue _consoleInputKeyCodes = new(ProgrammableComputerBuiState.MaxInputKeyCodes);

    [ViewVariables]
    private Dictionary<int, IntCircularQueue> _inputPortQueues = new();
    [ViewVariables]
    private Dictionary<int, IntCircularQueue> _outputPortQueues = new();

    /// <summary>
    ///     The start time exposed to the CPU via the clock port. Can be changed by the CPU.
    /// </summary>
    [ViewVariables]
    public TimeSpan StartTime { get; private set; } = timing.CurTime;

    /// <summary>
    ///     Source of randomness.
    /// </summary>
    [ViewVariables]
    public RobustRandom RandomDevice { get; private set; } = new();


    public void SetRandomDeviceSeed(int seed) => RandomDevice.SetSeed(seed);


    // The below methods may be called from different threads. We should be concerned about thread safety.
    public override bool TryWrite(int port, CpuMemoryCell message)
    {
        switch (port)
        {
            case ConsolePort:
                lock (_consoleOutput)
                    _consoleOutput.Enqueue((char) message.Int32);
                return true;

            case DiskPort:
                // Disk IO is currently not implemented.
                return false;

            case RandomPort:
                SetRandomDeviceSeed(message.Int32);
                return true;

            case ClockPort:
                // Writing to the clock port changes StartTime so to be the number of milliseconds away from the real CurTime
                StartTime = timing.CurTime - TimeSpan.FromMilliseconds(message.Int32);
                return true;

            case >=FirstPinPort:
            {
                var portNumber = port - FirstPinPort;
                if (portNumber >= ent.Comp.OutputPorts)
                    throw new CpuExecutionException(CpuErrorCode.InvalidPort);

                lock (_outputPortQueues)
                {
                    var queue = GetPortQueueOrDefault(_outputPortQueues, portNumber);
                    if (queue.IsFull())
                        return false; // Make the cpu wait

                    queue.Enqueue(message.Int32);
                    system.MarkForPortsUpdate(ent);
                }

                return true;
            }

            default:
                throw new CpuExecutionException(CpuErrorCode.InvalidPort);
        }
    }

    public override (bool success, CpuMemoryCell data) TryRead(int port)
    {
        switch (port)
        {
            case ConsolePort:
                lock (_consoleInputKeyCodes)
                {
                    if (_consoleInputKeyCodes.IsEmpty())
                        return (false, CpuMemoryCell.Zero);

                    return (true, CpuMemoryCell.FromInt32(_consoleInputKeyCodes.Dequeue()));
                }

            case DiskPort:
                // Disk IO is currently not implemented.
                return (false, CpuMemoryCell.Zero);

            case RandomPort:
                var rng = RandomDevice.Next();
                return (true, CpuMemoryCell.FromInt32(rng));

            case ClockPort:
                // Clock simply returns the time since startup in milliseconds.
                var diff = (int) (timing.CurTime - StartTime).TotalMilliseconds;
                return (true, CpuMemoryCell.FromInt32(diff));

            // Ports 21..24 - check if pin 1..4 has inputs
            case >= FirstCheckInputPort:
            {
                var portNumber = port - FirstCheckInputPort;
                if (portNumber >= ent.Comp.InputPorts)
                    throw new CpuExecutionException(CpuErrorCode.InvalidPort);

                lock (_inputPortQueues)
                {
                    var hasInput = _inputPortQueues.TryGetValue(portNumber, out var queue) && !queue.IsEmpty();
                    return (true, hasInput ? CpuMemoryCell.One : CpuMemoryCell.Zero);
                }
            }

            // Ports 11.14 - read pins 1..4
            case >= FirstPinPort:
            {
                var portNumber = port - FirstPinPort;
                if (portNumber >= ent.Comp.InputPorts)
                    throw new CpuExecutionException(CpuErrorCode.InvalidPort);

                lock (_inputPortQueues)
                {
                    if (!_inputPortQueues.TryGetValue(portNumber, out var queue) || queue.IsEmpty())
                        return (false, CpuMemoryCell.Zero);

                    return (true, CpuMemoryCell.FromInt32(queue.Dequeue()));
                }
            }

            default:
                throw new CpuExecutionException(CpuErrorCode.InvalidPort);
        }
    }

    // Api methods. They may be slow, but they are thread-safe. Hopefully.
    public CharCircularQueue GetConsoleOutput()
    {
        lock (_consoleOutput)
            return _consoleOutput;
    }

    /// <summary>
    ///     Write a key code into the console output queue of the computer, showing it on the terminal.
    /// </summary>
    public void WriteConsoleOutput(char c)
    {
        lock (_consoleOutput)
            _consoleOutput.Enqueue(c);
    }

    /// <summary>
    ///     Write a string into the console output queue of the computer, showing it on the terminal.
    /// </summary>
    public void WriteConsoleOutput(string str)
    {
        lock (_consoleOutput)
            _consoleOutput.Append(str);
    }

    /// <summary>
    ///     Clears the console output queue.
    /// </summary>
    public void ClearConsoleOutput()
    {
        lock (_consoleOutput)
            _consoleOutput.ClearFast();
    }

    public void ClearConsoleInput()
    {
        lock (_consoleInputKeyCodes)
            _consoleInputKeyCodes.ClearFast();
    }

    public void ClearAll()
    {
        ClearConsoleOutput();
        ClearConsoleInput();
        lock (_outputPortQueues)
        {
            foreach (var (_, q) in _outputPortQueues)
                q.ClearFast();
        }

        lock (_inputPortQueues)
        {
            foreach (var (_, q) in _inputPortQueues)
                q.ClearFast();
        }
    }

    [Access(typeof(ProgrammableComputerHostSystem), Other = AccessPermissions.None)]
    public Dictionary<int, int[]> GetAndClearPortOutputs()
    {
        lock (_outputPortQueues)
        {
            var res = new Dictionary<int, int[]>(_outputPortQueues.Count);
            foreach (var (port, queue) in _outputPortQueues)
            {
                res[port] = queue.ToArray();
                queue.ClearFast();
            }

            return res;
        }
    }

    /// <summary>
    ///     Write a key code to the input queue for the computer to read.
    /// </summary>
    public void WriteConsoleInput(RawKeyStroke keyCode)
    {
        lock (_consoleInputKeyCodes)
            _consoleInputKeyCodes.Enqueue(keyCode.EffectiveScanCode);
    }


    /// <summary>
    ///     Write a string to the input queue for the computer to read. Assumes input is ASCII, as unicode input is not currently supported.
    /// </summary>
    public void WriteConsoleInput(string text)
    {
        lock (_consoleInputKeyCodes)
        {
            foreach (var c in text)
            {
                if (!char.IsAscii(c))
                    continue;

                _consoleInputKeyCodes.Enqueue(c);
            }
        }
    }

    /// <summary>
    ///     Try to write into a specific port. Note: this uses "raw" port numbers, which does not include console/disk ports (everything below FirstPinPort).
    /// </summary>
    public bool TryWritePortInput(int port, CpuMemoryCell data)
    {
        if (port < 0 || port >= ent.Comp.InputPorts)
            return false;

        lock (_inputPortQueues)
            GetPortQueueOrDefault(_inputPortQueues, port).Enqueue(data.Int32);

        return true;
    }

    /// <summary>
    ///     Try to get a queue for a specific port. Note: this uses "raw" port numbers, which does not include console/disk ports (everything below FirstPinPort).
    /// </summary>
    private IntCircularQueue GetPortQueueOrDefault(Dictionary<int, IntCircularQueue> queues, int index, int fallbackSize = PortQueueSize)
    {
        if (!queues.TryGetValue(index, out var queue))
            queues[index] = queue = new(fallbackSize);

        return queue;
    }
}
