using System.Threading;
using Content.Server._Floof.NebulaComputing.VirtualCPU.Assembly;
using Content.Server._Floof.NebulaComputing.VirtualCPU.Cpu;
using NUnit.Framework;
using static Content.Tests.Server._Floof.NebulaComputing.VirtualCpuTestUtil;

namespace Content.Tests.Server._Floof.NebulaComputing;

[TestFixture]
[TestOf(typeof(VirtualCpuAssemblyCompiler))]
public sealed class VirtualCpuAssemblyCompilerTest
{
    [Test]
    public void TestSimpleAssembly()
    {
        // Just a bunch of code to test various instructions.
        // Includes a section-function.
        var asm = """
            .start code;
            .section data {
                int wowie 25;
                int 10;
            }
            .section code {
                nop; nop; nop;

                mov rax, 2;
                add rax, rax, 3;         // 2 + 3
                mul rax, rax, [wowie];   // * 25 = 125

                // Output char 125 two times
                call print;
                call print;

                // This should output 0 and then 125 again
                push rax;
                push 0;
                call printStackFree;
                call printStackFree;

                halt;
            }

            // Print the value in rax
            .section print {
                out 0, rax;
                ret;
            }

            // Print the value on the stack and remove it
            .section printStackFree {
                enter 0;
                mov rax, [rbp - 2]; // The argument is located below the return address and the old RBP
                out 0, rax;
                leave;
                ret 1;
            }
            """.Trim();

        var (code, entryPoint) = Assemble(asm);
        var c125 = (char) 125;
        TestSimpleCpu(entryPoint, code, expectedOutput: $"{c125}{c125}\0{c125}", debug: false);
    }

    [Test]
    public void TestMeowerAssembly()
    {
        var asm = """
            .start code;
            .section data {
                int repeats 8;
                char word "meow", 0x0A, 0;
            }
            .section code {
                mov rcx, [repeats]; // i = 8

                sentenceLoop:
                    mov rdx, word; // j = pointer to the current character
                    wordLoop:
                        mov rax, [rdx];
                        cmp rax, 0;
                        jmpeq wordLoop_end;
                        out 0, rax; // Print the character if it isn't 0
                        inc rdx, rdx; // j++
                        jmp wordLoop;

                    wordLoop_end:
                    dec rcx, rcx;
                    cmp rcx, 0;
                    jmpneq sentenceLoop;

                halt;
            }
        """;

        var (code, entryPoint) = Assemble(asm);
        TestSimpleCpu(entryPoint, code, expectedOutput: $"meow\nmeow\nmeow\nmeow\nmeow\nmeow\nmeow\nmeow\n", debug: false);
    }

    [Test]
    public void TestDataDeclarationsAndLabelAddresses()
    {
        var asm = """
            .start code;
            .section data {
                int first 65;
                char word "BC", 0;
                float pi 3.5;
            }
            .section code {
                mov rax, [first];
                out 0, rax;

                mov rdx, word;
                mov rax, [rdx];
                out 0, rax;

                halt;
            }
            """;

        var (code, entryPoint) = Assemble(asm);
        TestSimpleCpu(entryPoint, code, expectedOutput: "AB");

        // The first cell is the section boundary of the data section, followed by the data itself.
        Assert.That(code[(int) entryPoint - 1], Is.EqualTo((int) InstructionSet.SectionBoundary));
        Assert.That(code[0], Is.EqualTo((int) InstructionSet.SectionBoundary));
        Assert.That(code[1], Is.EqualTo(65));
        Assert.That(code[2], Is.EqualTo('B'));
        Assert.That(code[3], Is.EqualTo('C'));
        Assert.That(code[4], Is.EqualTo(0));
        Assert.That(code[5], Is.EqualTo(CpuMemoryCell.FromSingle(3.5f).Int32));
    }

    [Test]
    public void TestArrayRepeatSyntax()
    {
        var asm = """
            .start code;
            .section data {
                int zeros 0[1000];
                float ones 1.0[4];
                int mixed 0[3], 7;
            }
            .section code {
                halt;
            }
            """;

        var (code, entryPoint) = Assemble(asm);

        // Data section: boundary, then 1000 zeros, 4 floats, 3 zeros and 7.
        Assert.That(code[0], Is.EqualTo((int) InstructionSet.SectionBoundary));
        for (var i = 1; i <= 1000; i++)
            Assert.That(code[i], Is.EqualTo(0));

        var one = CpuMemoryCell.FromSingle(1.0f).Int32;
        for (var i = 1001; i <= 1004; i++)
            Assert.That(code[i], Is.EqualTo(one));

        Assert.That(code[1005], Is.EqualTo(0));
        Assert.That(code[1006], Is.EqualTo(0));
        Assert.That(code[1007], Is.EqualTo(0));
        Assert.That(code[1008], Is.EqualTo(7));
        Assert.That(code[1009], Is.EqualTo((int) InstructionSet.SectionBoundary));
        Assert.That(code[(int) entryPoint - 1], Is.EqualTo((int) InstructionSet.SectionBoundary));
    }

    [Test]
    public void TestArrayRepeatInvalidCountFails()
    {
        var asm = """
            .start code;
            .section data {
                int zeros 0[0];
            }
            .section code {
                halt;
            }
            """;

        var compiler = new VirtualCpuAssemblyCompiler();
        var result = compiler.Compile(asm, CancellationToken.None);

        Assert.That(result.Success, Is.False);
        Assert.That(compiler.Errored, Is.True);
        Assert.That(compiler.Errors, Has.Some.Contains("Repeat count must be a positive integer"));
    }

    [Test]
    public void TestArrayRepeatOnStringFails()
    {
        var asm = """
            .start code;
            .section data {
                char word "ab"[3];
            }
            .section code {
                halt;
            }
            """;

        var compiler = new VirtualCpuAssemblyCompiler();
        var result = compiler.Compile(asm, CancellationToken.None);

        Assert.That(result.Success, Is.False);
        Assert.That(compiler.Errored, Is.True);
        Assert.That(compiler.Errors, Has.Some.Contains("Cannot use repeat syntax"));
    }

    [Test]
    public void TestConditionalJumpMnemonics()
    {
        var asm = """
            .start code;
            .section code {
                jmpeq 0;
                jmpneq 0;
                jmpg 0;
                jmpl 0;
                jmpge 0;
                jmpgeq 0;
                jmple 0;
                jmpleq 0;
                jmpc 0 equal;
                halt;
            }
            """;

        var (code, entryPoint) = Assemble(asm);
        var expectedTypes = new[]
        {
            JumpType.Equal, JumpType.NotEqual, JumpType.Greater, JumpType.Lower,
            JumpType.GreaterEq, JumpType.GreaterEq, JumpType.LowerEq, JumpType.LowerEq, JumpType.Equal
        };

        for (var i = 0; i < expectedTypes.Length; i++)
        {
            var instruction = CpuMemoryCell.FromInt32(code[(int) entryPoint + i * 2]).Instruction;
            Assert.That(instruction.RawOpcode, Is.EqualTo((byte) InstructionSet.JmpC));
            Assert.That(instruction.Reserved2, Is.EqualTo((byte) expectedTypes[i]));
        }
    }

    [Test]
    public void TestMissingStartSectionFails()
    {
        var asm = """
            .section code {
                halt;
            }
            """;

        var compiler = new VirtualCpuAssemblyCompiler();
        var result = compiler.Compile(asm, CancellationToken.None);

        Assert.That(result.Success, Is.False);
        Assert.That(result.Code, Is.Null);
        Assert.That(compiler.Errored, Is.True);
        Assert.That(compiler.Errors, Has.Some.Contains("No start section specified"));
    }

    [Test]
    public void TestNonexistentStartSectionFails()
    {
        var asm = """
            .start main;
            .section code {
                halt;
            }
            """;

        var compiler = new VirtualCpuAssemblyCompiler();
        var result = compiler.Compile(asm, CancellationToken.None);

        Assert.That(result.Success, Is.False);
        Assert.That(compiler.Errored, Is.True);
        Assert.That(compiler.Errors, Has.Some.Contains("Start section \"main\" does not exist"));
    }

    [Test]
    public void TestUnknownInstructionFails()
    {
        var asm = """
            .start code;
            .section code {
                frobnicate rax, 1;
                halt;
            }
            """;

        var compiler = new VirtualCpuAssemblyCompiler();
        var result = compiler.Compile(asm, CancellationToken.None);

        Assert.That(result.Success, Is.False);
        Assert.That(compiler.Errored, Is.True);
        Assert.That(compiler.Errors, Has.Some.Contains("Unknown instruction frobnicate"));
    }

    [Test]
    public void TestUndefinedLabelFails()
    {
        var asm = """
            .start code;
            .section code {
                jmp nowhere;
                halt;
            }
            """;

        var compiler = new VirtualCpuAssemblyCompiler();
        var result = compiler.Compile(asm, CancellationToken.None);

        Assert.That(result.Success, Is.False);
        Assert.That(compiler.Errored, Is.True);
        Assert.That(compiler.Errors, Has.Some.Contains("Label nowhere does not exist"));
    }
}
