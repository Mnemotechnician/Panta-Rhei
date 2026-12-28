using System;
using System.Text;
using System.Threading;
using Content.Server._Floof.NebulaComputing.VirtualCPU;
using Content.Server._Floof.NebulaComputing.VirtualCPU.Assembly;
using Content.Server._Floof.NebulaComputing.VirtualCPU.Cpu;
using Content.Shared._Floof.NebulaComputing.VirtualCPU;
using NUnit.Framework;


namespace Content.Tests.Server._Floof.NebulaComputing;


public static class VirtualCpuTestUtil
{
    public const int DefaultStackSize = 50;

    /// Convenience function to compose an opcode.
    public static int Opcode(
        InstructionSet op,
        CpuInstructionCell.DataLocation arg1 = CpuInstructionCell.DataLocation.Immediate,
        CpuInstructionCell.DataLocation arg2 = CpuInstructionCell.DataLocation.Immediate,
        CpuInstructionCell.DataLocation arg3 = CpuInstructionCell.DataLocation.Immediate,
        CpuInstructionCell.DataLocation arg4 = CpuInstructionCell.DataLocation.Immediate,
        byte type = 0)
    {
        var loc = CpuInstructionCell.EncodeDataLocations(arg1, arg2, arg3, arg4);
        return (int) new CpuInstructionCell { RawOpcode = (byte) op, DataLocationSpecifiers = loc, Reserved2 = type }.UInt32;
    }

    /// Convenience function to compose an address.
    public static int Addr(int addr, int offset = 0) => addr + offset;

    /// Convenience function to compose a register reference
    public static int Register(CpuRegister reg, short offset = 0, byte shift = 0) =>
        new CpuMemoryCell { Byte1 = (byte) reg, Middle = offset, Byte4 = shift }.Int32;

    public static (int[] code, uint entryPoint) Assemble(string asm)
    {
        var assembler = new VirtualCpuAssemblyCompiler();
        var (success, code, entryPoint) = assembler.Compile(asm, CancellationToken.None);

        Assert.That(assembler.Errors, Is.Null, "Found errors while assembling:\n" + string.Join('\n', assembler.Errors ?? []));
        Assert.That(success, Is.True, "No errors but failed to assemble");

        return (code!, entryPoint);
    }

    /// <summary>
    ///     Run a simple CPU with fixed input and expected output.
    /// </summary>
    public static void TestSimpleCpu(uint entryPoint, int[] program, string inputData = "", string expectedOutput = "", bool debug = false)
    {
        var cpu = CreateTestCpu(entryPoint, program, inputData);
        var assumedTicks = 0;

        // Simple debugger to log executed instructions
        var instructionLog = new StringBuilder();
        if (debug)
        {
            cpu.Debugger = (instruction) =>
            {
                instructionLog.Append(instruction);
                instructionLog.Append(" | ");
                return false;
            };
        }

        CpuErrorCode? ec = null;
        cpu.ErrorHandler += (errorCode, programCounter) =>
        {
            ec = errorCode;
            Console.WriteLine($"CPU emitted an error {errorCode} at PC={programCounter}.");
        };

        Console.WriteLine("CPU has started.");

        while (!cpu.Halted)
        {
            cpu.ProcessTicks(10);
            assumedTicks += 10;

            Assert.That(assumedTicks < 10000, "Endless loop in CPU detected.");
        }
        Console.WriteLine("CPU has halted.");

        if (debug)
            Console.WriteLine($"Executed the following:\n{instructionLog}");

        Assert.That(ec, Is.Null, $"CPU encountered error {ec}");
        Assert.That((cpu.IOProvider as ConsoleIoProvider)?.CombinedOutput,
            Is.EqualTo(expectedOutput));
    }

    public static VirtualCPU CreateTestCpu(uint entryPoint, int[] program, string inputData = "", uint stackSize = DefaultStackSize)
    {
        // The program occupies the first cells of the memory, the stack is allocated right after it.
        var memory = new int[program.Length + stackSize];
        Array.Copy(program, 0, memory, 0, program.Length);

        var cpu = new VirtualCPU(
            new StaticDataProvider(memory),
            new ConsoleIoProvider(inputData));

        cpu.ErrorHandler += (errorCode, programCounter) =>
        {
            Console.WriteLine($"CPU encountered error {errorCode}. PC={programCounter}");
            Console.WriteLine("Stack dump (top-to-bottom):");

            var i = 0;
            foreach (var value in cpu.DumpStack())
            {
                Console.WriteLine($"{i++}. Numeric {value.Int32}, char {value.Char}");
            }
        };
        cpu.StackBeginAddr = (uint) program.Length;
        cpu.StackSize = stackSize;
        cpu.Reset(entryPoint);
        return cpu;
    }

    public sealed class StaticDataProvider(int[] data) : VirtualCPUDataProvider
    {
        public int[] Data => data;

        public override CpuMemoryCell GetValue(uint address)
        {
            if (address >= Data.Length)
                throw new CpuExecutionException(CpuErrorCode.SegmentationFault);

            return CpuMemoryCell.FromInt32(Data[address]);
        }

        public override void SetValue(uint address, CpuMemoryCell value)
        {
            if (address >= Data.Length)
                throw new CpuExecutionException(CpuErrorCode.SegmentationFault);

            Data[address] = value.Int32;
        }
    }

    public sealed class ConsoleIoProvider(string constantInput) : VirtualCPUIOProvider
    {
        public string ConstantInput = constantInput;
        public int InputPos = 0;
        public string CombinedOutput = "";

        public override bool TryWrite(int port, CpuMemoryCell message)
        {
            Console.WriteLine($"On port {port}: {message.Char}  | {message.Int32}");
            CombinedOutput += message.Char;
            return true;
        }

        public override (bool success, CpuMemoryCell data) TryRead(int port)
        {
            return (true, CpuMemoryCell.FromInt32(ConstantInput[InputPos++]));
        }
    }
}
