using Content.Server._Floof.NebulaComputing.VirtualCPU.Cpu;
using Content.Shared._Floof.NebulaComputing.VirtualCPU;
using NUnit.Framework;
using static Content.Tests.Server._Floof.NebulaComputing.VirtualCpuTestUtil;

namespace Content.Tests.Server._Floof.NebulaComputing;

// Shorthands for convenience
using IS = InstructionSet;
using DL = CpuInstructionCell.DataLocation;
using JT = JumpType;
using BOT = BinaryOperationType;
using UOT = UnaryOperationType;

[TestFixture]
[TestOf(typeof(VirtualCPU))]
public sealed class VirtualCpuTest
{
    // This is beatiful. We have a total of 4 layers between the CPU and our code here.
    // The first layer is machine code. The second layer is C#'s IL running the program with our virtual CPU.
    // The third layer is the bytecode of the CPU. Finally, the fourth layer is this... pseudo-assembly language we are using here.
    // If aliens exist and they find this project, our race won't survive their judgment.
    [Test]
    public void TestSimpleProgramWithOutput()
    {
        var incInPlace = Opcode(IS.Unary, DL.Register, DL.Register, type: (byte) UOT.Inc);
        int[] program =
        [
            // Data section
            'h', 'e', 'l', 'l', 'o', ' ', 'w', 'o', 'r', 'l', 'd', '!', // Ints 0-11 - phrase to output
            0, 0, 0, 0, 0, 0, 0, 0, // 14-19 - padding ints

            // Code section - int 20
            Opcode(IS.Mov, DL.Register),               (int) CpuRegister.Rsrc, Addr(0),                     // mov rsrc, text
            // Label 23 - loop until the null character, output chars
            Opcode(IS.Mov, DL.Register, DL.Dynamic),   (int) CpuRegister.Rax,  (int) CpuRegister.Rsrc,      // mov rax, [rsrc]
            Opcode(IS.Cmp, DL.Register),               (int) CpuRegister.Rax,  0,                           // cmp rax, 0
            Opcode(IS.JmpC, type: (byte) JT.Equal),    Addr(39),                                            // jeq 36
            Opcode(IS.Out, DL.Immediate, DL.Register), 0,              (int) CpuRegister.Rax,               // out 0, rax
            incInPlace,                                   (int) CpuRegister.Rsrc, (int) CpuRegister.Rsrc,      // inc rsrc, rsrc
            Opcode(IS.Jmp),                            Addr(23),                                            // jmp 23
            // Label 39: end of loop
            Opcode(IS.Halt),                                                                                // halt
        ];

        TestSimpleCpu(20, program, "", "hello world!", debug: true);
    }

    [Test]
    public void TestEchoProgramWithIo()
    {
        var incInPlace = Opcode(IS.Unary, DL.Register, DL.Register, type: (byte) UOT.Inc);
        int[] program =
        {
            // Data section
            'w', 'r', 'i', 't', 'e', ' ', 's', 't', 'r', 'i', 'n', 'g', '\n', 0, // Ints 0-13 - phrase to output
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, // Ints 14-29 - empty string buffer
            // Note: with long enough input, this will overflow and write over the code section
            // Very safe innit? Smth smth buffer overflow attacks in ss14

            // Code section - int 30 - Jump over the function
            Opcode(IS.Jmp), Addr(60),

            // Label 32 - FUNCTION - write a null-terminated string to console specified by the address on the stack.
            // RSRC - current char address, RAX - current char
            Opcode(IS.Enter),                          0,                                                                       // enter
            Opcode(IS.Mov, DL.Register, DL.Dynamic),   Register(CpuRegister.Rsrc), Register(CpuRegister.Rbp, -2), // move rsrc, [RBP-2]
            // Label 37 - begin inner string loop
            Opcode(IS.Mov, DL.Register, DL.Dynamic),   Register(CpuRegister.Rax),  Register(CpuRegister.Rsrc),          // move rax, [rsrc]
            Opcode(IS.Cmp, DL.Register),               Register(CpuRegister.Rax),  0,                                       // cmp rax, 0
            Opcode(IS.JmpC, type: (byte) JT.Equal),    Addr(53),                                                                // jeq 48
            Opcode(IS.Out, DL.Immediate, DL.Register), 0,                  Register(CpuRegister.Rax),                       // out 0, rax
            incInPlace,                                    Register(CpuRegister.Rsrc), Register(CpuRegister.Rsrc),         // inc rsrc, rsrc
            Opcode(IS.Jmp),                            Addr(37),                                                                // jmp 37
            // Label 53: function end
            Opcode(IS.Leave),                                                                                                   // leave
            Opcode(IS.Ret), 1,                                                                                                  // ret 1

            (int) IS.SectionBoundary, 0, 0, 0, // Padding

            // Label 60 - main
            Opcode(IS.Push), Addr(0),        // push 0; push the address of the string on the stack
            Opcode(IS.Call), Addr(32),       // call 32; call the function

            // Labl 64 - prepare read loop
            // RDST - pointer to the destination, RAX - current character
            Opcode(IS.Mov, DL.Register),             Register(CpuRegister.Rdst), Addr(14),                       // mov rdst, 14
            // Label 67 - read loop
            Opcode(IS.In, arg2: DL.Register),        0,                  Register(CpuRegister.Rax),              // in 0, rax
            Opcode(IS.Cmp, DL.Register),             Register(CpuRegister.Rax),  0,                              // cmp rax, 0
            Opcode(IS.JmpC, type: (byte) JT.Equal),  Addr(83),                                                       // jeq 83
            Opcode(IS.Mov, DL.Dynamic, DL.Register), Register(CpuRegister.Rdst), Register(CpuRegister.Rax),  // mov [rdst], rax
            incInPlace,                                  Register(CpuRegister.Rdst), Register(CpuRegister.Rdst),// inc rdst, rdst
            Opcode(IS.Jmp),                          Addr(67),                                                       // jmp 67

            // Label 83 - end read loop, echo the string back
            Opcode(IS.Push),  Addr(14),
            Opcode(IS.Call),  Addr(32),
            Opcode(IS.Halt),
        };

        TestSimpleCpu(30, program, "chicken nuggies\0", "write string\nchicken nuggies", debug: false);
    }

    [Test]
    public void TestStackPushPop()
    {
        int[] program =
        [
            Opcode(IS.Push), 65,
            Opcode(IS.Push), 66,
            Opcode(IS.Pop, DL.Register),  (int) CpuRegister.Rax,
            Opcode(IS.Out, DL.Immediate, DL.Register), 0, (int) CpuRegister.Rax,
            Opcode(IS.Pop, DL.Register),  (int) CpuRegister.Rax,
            Opcode(IS.Out, DL.Immediate, DL.Register), 0, (int) CpuRegister.Rax,
            Opcode(IS.Halt),
        ];

        TestSimpleCpu(0, program, expectedOutput: "BA");
    }

    [Test]
    public void TestArithmeticAndConditionalJump()
    {
        int[] program =
        [
            Opcode(IS.Mov, DL.Register), (int) CpuRegister.Rax, 'A',             // mov rax, 'A'
            Opcode(IS.Out, DL.Immediate, DL.Register), 0, (int) CpuRegister.Rax, // loop: out 0, rax
            Opcode(IS.Unary, DL.Register, DL.Register, type: (byte) UOT.Inc), (int) CpuRegister.Rax, (int) CpuRegister.Rax, // inc rax, rax
            Opcode(IS.Cmp, DL.Register), (int) CpuRegister.Rax, 'D',             // cmp rax, 'D'
            Opcode(IS.JmpC, type: (byte) JT.Lower), Addr(3),                     // jmpc loop lower
            Opcode(IS.Halt),
        ];

        TestSimpleCpu(0, program, expectedOutput: "ABC");
    }

    [Test]
    public void TestYieldSkipsRemainingTurn()
    {
        int[] program =
        [
            Opcode(IS.Out, DL.Immediate, DL.Immediate), 0, 'A',
            Opcode(IS.Yield),
            Opcode(IS.Out, DL.Immediate, DL.Immediate), 0, 'B',
            Opcode(IS.Halt),
        ];

        var cpu = CreateTestCpu(0, program);

        cpu.ProcessTicks(100);
        Assert.That(cpu.Halted, Is.False);
        Assert.That((cpu.IOProvider as ConsoleIoProvider)?.CombinedOutput, Is.EqualTo("A"));

        cpu.ProcessTicks(100);
        Assert.That(cpu.Halted, Is.True);
        Assert.That((cpu.IOProvider as ConsoleIoProvider)?.CombinedOutput, Is.EqualTo("AB"));
    }

    [Test]
    public void TestDivisionByZeroHaltsWithError()
    {
        int[] program =
        [
            // div rax, 10, 0
            Opcode(IS.Binary, DL.Register, DL.Immediate, DL.Immediate, type: (byte) BOT.Div), (int) CpuRegister.Rax, 10, 0,
            Opcode(IS.Halt),
        ];

        var cpu = CreateTestCpu(0, program);
        CpuErrorCode? ec = null;
        cpu.ErrorHandler += (errorCode, _) => ec = errorCode;

        cpu.ProcessTicks(100);

        Assert.That(cpu.Halted, Is.True);
        Assert.That(ec, Is.EqualTo(CpuErrorCode.DivisionByZero));
        Assert.That((cpu.IOProvider as ConsoleIoProvider)?.CombinedOutput, Is.Empty);
    }

    [Test]
    public void TestSegmentationFaultOnInvalidMemoryAccess()
    {
        int[] program =
        [
            // mov rax, [100]
            Opcode(IS.Mov, DL.Register, DL.Static), (int) CpuRegister.Rax, 100,
            Opcode(IS.Halt),
        ];

        var cpu = CreateTestCpu(0, program);
        CpuErrorCode? ec = null;
        cpu.ErrorHandler += (errorCode, _) => ec = errorCode;

        cpu.ProcessTicks(100);

        Assert.That(cpu.Halted, Is.True);
        Assert.That(ec, Is.EqualTo(CpuErrorCode.SegmentationFault));
    }
}
