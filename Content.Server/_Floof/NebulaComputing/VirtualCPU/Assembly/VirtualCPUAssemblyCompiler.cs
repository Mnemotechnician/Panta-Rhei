using System.Text;
using System.Threading;
using Content.Server._Floof.NebulaComputing.VirtualCPU.Cpu;
using Content.Shared._Floof.NebulaComputing.VirtualCPU;
using Content.Shared._Floof.NebulaComputing.Compilers;

namespace Content.Server._Floof.NebulaComputing.VirtualCPU.Assembly;

// Shorthands
using IS = InstructionSet;
using DL = CpuInstructionCell.DataLocation;
using BS = BinaryOperationType;

// Shush
// ReSharper disable BadControlBracesLineBreaks
// ReSharper disable MissingLinebreak

/// <summary>
///    Compiles assembly code into the binary format.
///    Not thread-safe. Use sparingly.
/// </summary>
public sealed partial class VirtualCpuAssemblyCompiler : CompilerBase
{
    private const int MaxDataCells = 1_000_000;

    private static readonly Dictionary<string, byte> SimpleInstructions = new()
    {
        {"nop",     (byte) IS.Nop},
        {"halt",    (byte) IS.Halt},
        {"yield",   (byte) IS.Yield},
        {"leave",   (byte) IS.Leave},
        {"invalid", (byte) IS.Invalid}
    };

    private static readonly Dictionary<string, byte> BinaryOperations = new()
    {
        {"add",  (byte) BS.Add},
        {"fadd", (byte) BS.Add | 0x80},
        {"sub",  (byte) BS.Sub},
        {"fsub", (byte) BS.Sub | 0x80},
        {"mul",  (byte) BS.Mul},
        {"fmul", (byte) BS.Mul | 0x80},
        {"div",  (byte) BS.Div},
        {"fdiv", (byte) BS.Div | 0x80},
        {"mod",  (byte) BS.Mod},
        {"fmod", (byte) BS.Mod | 0x80},
        {"and",  (byte) BS.And},
        {"or",   (byte) BS.Or},
        {"xor",  (byte) BS.Xor},
        {"fpow", (byte) BS.Pow | 0x80}
    };

    private static readonly Dictionary<string, byte> UnaryOperations = new()
    {
        {"neg",    (byte) UnaryOperationType.Neg},
        {"fneg",   (byte) UnaryOperationType.Neg | 0x80},
        {"abs",    (byte) UnaryOperationType.Abs},
        {"fabs",   (byte) UnaryOperationType.Abs | 0x80},
        {"not",    (byte) UnaryOperationType.Not},
        {"fsqrt",  (byte) UnaryOperationType.Sqrt | 0x80},
        {"fsin",   (byte) UnaryOperationType.Sin | 0x80},
        {"fcos",   (byte) UnaryOperationType.Cos | 0x80},
        {"ftan",   (byte) UnaryOperationType.Tan | 0x80},
        {"fasin",  (byte) UnaryOperationType.Asin | 0x80},
        {"facos",  (byte) UnaryOperationType.Acos | 0x80},
        {"fatan",  (byte) UnaryOperationType.Atan | 0x80},
        {"inc",    (byte) UnaryOperationType.Inc},
        {"finc",   (byte) UnaryOperationType.Inc | 0x80},
        {"dec",    (byte) UnaryOperationType.Dec},
        {"fdec",   (byte) UnaryOperationType.Dec | 0x80},
        {"ffloor", (byte) UnaryOperationType.Floor | 0x80},
        {"fceil",  (byte) UnaryOperationType.Ceil | 0x80},
        {"fround", (byte) UnaryOperationType.Round | 0x80},
        {"ftrunc", (byte) UnaryOperationType.Trunc | 0x80},
        {"flog",   (byte) UnaryOperationType.Log | 0x80}
    };

    private static readonly Dictionary<string, JumpType> JumpInstructions = new()
    {
        {"jmpeq",  JumpType.Equal},
        {"jmpneq", JumpType.NotEqual},
        {"jmpg",   JumpType.Greater},
        {"jmpl",   JumpType.Lower},
        {"jmpge",  JumpType.GreaterEq},
        {"jmpgeq", JumpType.GreaterEq},
        {"jmple",  JumpType.LowerEq},
        {"jmpleq", JumpType.LowerEq}
    };

    private string _input = default!;
    private CancellationToken _ct = default!;

    private int _pos;
    private List<int> _output = new();
    private List<string> _errors = new();
    private List<Section> _sections = new();
    private List<Label> _labels = new();
    private StringBuilder _idBuilder = new();
    private List<(int addressIntegerPosition, string targetLabel)> _labelledAddresses = new();

    /// <summary>Address at which the next written value will appear. </summary>
    private int CurrentAddress => _output.Count;
    private bool EndReached => _pos >= _input.Length;
    private string? _startSectionName;
    private Section? CurrentSection = null;

    // Misc
    private int _lastYield = 0; // Last pos where we yielded the thread


    /// <summary>
    ///     Not null after Compile() is called if there were any errors during compilation.
    /// </summary>
    public override List<string>? Errors { get; protected set; }
    /// <summary>
    ///     Not null after Compile() is called.
    /// </summary>
    public List<int>? Output;


    public override CompilerBase New()
    {
        return new VirtualCpuAssemblyCompiler();
    }

    public override void Reset()
    {
        _input = string.Empty;
        _ct = CancellationToken.None;
        _pos = 0;
        _output.Clear();
        _errors.Clear();
        _sections.Clear();
        _labels.Clear();
        _labelledAddresses.Clear();
        _startSectionName = null;
        CurrentSection = null;
        _lastYield = 0;
        Errors = null;
        Output = null;
    }

    public override CompilationResult Compile(string input, CancellationToken ct)
    {
        Reset();
        _input = input;
        _ct = ct;

        // Read the input and parse it
        while (_pos < _input.Length)
        {
            var oldPos = _pos;
            TopLevelStatement();

            // Failsafe because i've already had such an incident. 9 of these will abort
            if (oldPos == _pos)
                Error("Assembly reader did not advance. This is a bug in the compiler. Please report it. ");

            if (_errors.Count > 9) {
                _errors.Add("Too many errors. Aborting compilation."); // Not using Error() cause we don't need a line number
                break;
            }

            YieldOrAbortIfNecessary();
        }

        if (Errored)
            return CompilationResult.Failure;

        // Resolve labels
        foreach (var (jumpAddr, label) in _labelledAddresses)
        {
            // Jump to label is only possible within the same section. Jump to section is allowed everywhere.
            // TODO: disabled. Find a way to support referencing data labels everywhere?
            if (_labels.Find(it => it.Name == label/* && it.inSection == CurrentSection*/) is { } targetLabel)
                _output[jumpAddr] = targetLabel.StartAddress;
            else if (_sections.Find(it => it.Name == label) is { } targetSection)
                _output[jumpAddr] = targetSection.StartAddress;
            else
                Error($"Label {label} does not exist", jumpAddr);
        }

        if (Errored)
            return CompilationResult.Failure;

        // Find the main section
        Section? startSection = null;
        if (_startSectionName == null)
            _errors.Add("No start section specified. Specify one with .start <name>");
        else if (_sections.Find(it => it.Name == _startSectionName) is not {} maybeStartSection)
            _errors.Add($"Start section \"{_startSectionName}\" does not exist.");
        else
            startSection = maybeStartSection;

        Output = _output;
        Errors = _errors.Count > 0 ? _errors : null;

        if (Errored)
            return CompilationResult.Failure;

        return new(true, _output.ToArray(), (uint) startSection!.StartAddress);
    }

    /// <summary>
    ///     Compiler instruction or section definition.
    /// </summary>
    private void TopLevelStatement()
    {
        YieldOrAbortIfNecessary();

        SkipWS();
        if (EndReached) {
            // May be a trailing newline or something that was skipped in SkipWS. This is fine.
            return;
        }

        if (Match(".section", false)) {
            if (Identifier() is not { } name) {
                Error("Expected a section name");
                name = "ERROR";
            }

            if (!MatchOrError("{"))
            {
                Error($"Expected a section opening bracket.");
                return;
            }

            // Output invalid instructions before and after the section
            // This is to ensure the executor will never reach the end of section
            // and immediately start executing the next section (which may be a procedure etc)
            Write((int) IS.SectionBoundary);

            var section = new Section(name, CurrentAddress);
            _sections.Add(section);

            // Pass 1 - read everything within
            while (!Match("}"))
            {
                CurrentSection = section; // Inside of the loop in case of nested sections if those are ever added
                SectionStatement();

                if (_pos < _input.Length)
                    continue;

                Error("Expected a closing brace");
                break;
            }

            Write((int) IS.SectionBoundary);

            return;
        } else if (Match(".start", false)) {
            var name = Identifier();
            _startSectionName = name;
            EndOfStatement();
            return;
        } else if (Match(";", false)) {
            return;
        }

        Error("Expected a top-level statement");
        SkipUntilTerminator();
    }

    private void SectionStatement()
    {
        YieldOrAbortIfNecessary();

        SkipWS();
        if (Peek() == '.')
        {
            // Nested sections???
            // Don't try this at home
            TopLevelStatement();
            // This will expect two semicolons at the end. Maybe just don't use nested sections??? To do: fix it, or don't.
            return;
        }

        if (Peek() == ';')
        {
            Next();
            return;
        }

        // It's an instruction or a label.
        // Instruction itself
        if (Identifier() is not {} name)
        {
            var next = Next();
            Error($"Expected instruction or label name, closing bracket, or semicolon. Found '{next}'.");
            return;
        }

        // Identifier followed by a colon is a label
        // God, this is turning into such a mess
        if (Match(":"))
        {
            _labels.Add(new(name, CurrentAddress, CurrentSection));
            return;
        }

        // Simple instructions with no arguments
        name = name.ToLower();
        if (SimpleInstructions.TryGetValue(name, out var simpleId))
        {
            Write(simpleId);
            EndOfStatement();
            return;
        }

        // Binary operations
        if (BinaryOperations.TryGetValue(name, out var operationType))
        {
            EmitInstruction(IS.Binary, operationType, Operands(3, 0));
            EndOfStatement();
            return;
        }

        // Unary operations
        if (UnaryOperations.TryGetValue(name, out var unaryType))
        {
            EmitInstruction(IS.Unary, unaryType, Operands(2, 0));
            EndOfStatement();
            return;
        }

        // Conditional jumps (mnemonics, legacy jmpc is handled below)
        if (JumpInstructions.TryGetValue(name, out var jumpType))
        {
            EmitInstruction(IS.JmpC, (byte) jumpType, Operands(1));
            EndOfStatement();
            return;
        }

        switch (name)
        {
            case "mov":
                EmitInstruction(IS.Mov, Operands(2, 0));
                break;

            case "push":
                EmitInstruction(IS.Push, Operands(1));
                break;

            case "pop":
                EmitInstruction(IS.Pop, Operands(1));
                break;

            case "jmp":
                EmitInstruction(IS.Jmp, Operands(1));
                break;

            case "jmpc":
            {
                var target = ParseOperand();
                var type = JumpTypeOrError();
                EmitInstruction(IS.JmpC, (byte) type, target);
                break;
            }

            case "cmp":
            case "fcmp":
            case "ucmp":
            {
                var type = name switch
                {
                    "cmp" => OperandType.Int,
                    "fcmp" => OperandType.Float,
                    _ => OperandType.Uint
                };
                EmitInstruction(IS.Cmp, (byte) type, Operands(2));
                break;
            }

            case "out":
                EmitInstruction(IS.Out, Operands(2));
                break;

            case "in":
                EmitInstruction(IS.In, Operands(2, 1));
                break;

            case "call":
                EmitInstruction(IS.Call, Operands(1));
                break;

            case "ret":
            {
                SkipWS();
                var num = Peek() is ';' or '}' or '\0' ? new(DL.Immediate, 0) : ParseOperand();
                EmitInstruction(IS.Ret, num);
                break;
            }

            case "enter":
                EmitInstruction(IS.Enter, Operands(1));
                break;

            // TOGO: GENERATE INITIALIZER PREAMBLE!
            case "int":
            case "char":
            case "float":
            {
                // Optional label
                if (Identifier() is {} label)
                    _labels.Add(new(label, CurrentAddress, CurrentSection));

                // First initializer always exists, rest way or may not
                // ARRAY SUPPORT HOLY SHIT
                do
                {
                    CpuMemoryCell? init = null;
                    string? str = null;
                    if (name == "char" || name == "int") {
                        // Both are essentially the same.
                        // This one supports both strings and single characters
                        if (AnyString() is { } s)
                            str = s;
                        else if (Integer() is { } c)
                            init = CpuMemoryCell.FromInt32(c);
                        else {
                            Error("Expected a string or integer initializer");
                            SkipUntilTerminator();
                            continue;
                        }
                    } else {
                        init = CpuMemoryCell.FromSingle(Float() ?? 0f);
                    }

                    // [N] at the end repeats the initializer N times in total
                    var repeatTimes = 1;
                    if (Match("["))
                    {
                        if (str is not null)
                        {
                            // This is simply because i'm lazy. Fix this when making a lexer.
                            Error("Cannot use repeat syntax (square brackets) on a string initializer");
                            SkipToClosingBracket();
                            continue;
                        }

                        if (Integer() is not { } count || count < 1)
                        {
                            Error("Repeat count must be a positive integer");
                            SkipToClosingBracket();
                            continue;
                        }

                        repeatTimes = count;
                        if (!MatchOrError("]")) {
                            SkipUntilTerminator();
                            continue;
                        }
                    }

                    var cellsToWrite = (long) (str?.Length ?? 1) * repeatTimes;
                    if (_output.Count + cellsToWrite > MaxDataCells) {
                        Error($"Data definition exceeds the maximum of {MaxDataCells} cells");
                        SkipUntilTerminator();
                        continue;
                    }

                    if (str is not null) {
                        foreach (var c in str)
                            Write(c);
                    } else {
                        for (var i = 0; i < repeatTimes; i++)
                            Write(init!.Value.Int32);
                    }
                } while (Match(","));

                break;
            }

            default:
                Error($"Unknown instruction {name}");
                break;
        }

        EndOfStatement();
    }

    /// <summary>
    ///     Reads a comma-separated list of a fixed number of operands.
    ///     If <paramref name="destinationIndex"/> matches an operands index, throws an error if that operand is an immediate value (cannot be written to).
    /// </summary>
    private Operand[] Operands(int count, int destinationIndex = -1)
    {
        var operands = new Operand[count];
        for (var i = 0; i < count; i++)
        {
            if (i > 0 && !MatchOrError(","))
                break;

            var operand = ParseOperand();
            operands[i] = operand;

            if (destinationIndex == i && operand.Location == DL.Immediate)
                Error($"Destination operand #{destinationIndex + 1} cannot be an immediate value. You are likely missing brackets around a variable name.");
        }

        return operands;
    }

    /// <summary>
    ///     Writes an instruction cell followed by the cells of its operands.
    /// </summary>
    private void EmitInstruction(IS instruction, params Operand[] operands) => EmitInstruction(instruction, 0, operands);

    /// <summary>
    ///     Writes an instruction cell followed by the cells of its operands.
    /// </summary>
    private void EmitInstruction(IS instruction, byte reserved, params Operand[] operands)
    {
        byte locations = 0;
        for (var i = 0; i < operands.Length; i++)
            locations |= (byte) ((byte) operands[i].Location << (i * 2));

        Write(unchecked((int) new CpuInstructionCell {
            RawOpcode = (byte) instruction,
            DataLocationSpecifiers = locations,
            Reserved2 = reserved
        }.UInt32));

        foreach (var operand in operands)
        {
            if (operand.Label is not null)
                _labelledAddresses.Add((CurrentAddress, operand.Label));
            Write(operand.Value);
        }
    }

    /// <summary>
    ///     Parses a single instruction operand.
    /// </summary>
    private Operand ParseOperand()
    {
        SkipWS();

        if (Match("["))
        {
            SkipWS();
            var identifier = Identifier();
            if (identifier is not null && RegisterHelpers.TryParse(identifier, out var register))
            {
                short offset = 0;
                byte shift = 0;

                while (true)
                {
                    if (Match("]"))
                        break;

                    if (Match("+"))
                    {
                        if (Integer() is not { } value) {
                            Error("Expected an integer offset");
                            break;
                        }
                        offset += (short) value;
                    }
                    else if (Match("-"))
                    {
                        if (Integer() is not { } value) {
                            Error("Expected an integer offset");
                            break;
                        }
                        offset -= (short) value;
                    }
                    else if (Match("<<"))
                    {
                        if (Integer() is not { } value) {
                            Error("Expected an integer shift");
                            break;
                        }
                        shift = (byte) value;
                    }
                    else
                    {
                        Error("Expected an offset, a shift or a closing bracket");
                        break;
                    }
                }

                return new(DL.Dynamic, RegisterOperand(register, offset, shift));
            }

            Operand staticOperand;
            if (identifier is not null)
                staticOperand = new(DL.Static, int.MaxValue, identifier);
            else if (Integer() is { } address)
                staticOperand = new(DL.Static, address);
            else {
                Error("Expected a memory address");
                staticOperand = new(DL.Static, 0);
            }

            MatchOrError("]");
            return staticOperand;
        }

        if (Integer() is { } immediate)
            return new(DL.Immediate, immediate);

        if (Identifier() is { } name)
        {
            if (RegisterHelpers.TryParse(name, out var register))
                return new(DL.Register, RegisterOperand(register));

            return new(DL.Immediate, int.MaxValue, name);
        }

        Error("Expected an operand");
        return new(DL.Immediate, 0);
    }

    /// <summary>
    ///     Encodes a register reference, optionally with an offset and a bitshift.
    /// </summary>
    private static int RegisterOperand(CpuRegister register, short offset = 0, byte shift = 0) =>
        new CpuMemoryCell { Byte1 = (byte) register, Middle = offset, Byte4 = shift }.Int32;

    private void EndOfStatement()
    {
        SkipWS();
        if (!Match(";"))
        {
            Error("Expected a semicolon after statement");
            SkipUntilTerminator();
        }

        SkipWS();
    }

    private (int, int) GetLineNumberAndPosAt(int position)
    {
        if (position >= _input.Length)
            return (-1, -1);

        var pos = 0;
        var line = 1;
        var posInLine = 1;
        while (pos < position)
        {
            if (_input[pos] == '\n')
            {
                line++;
                posInLine = 1;
            }
            pos++;
            posInLine++;
        }

        return (line, posInLine);
    }

    /// <summary>
    ///     Tries to match an identifier. Returns it if successful.
    /// </summary>
    /// <returns></returns>
    private string? Identifier()
    {
        SkipWS();

        var ch = Peek();
        if (!char.IsLetter(ch))
            return null;

        _idBuilder.Clear();
        do
        {
            _idBuilder.Append(ch);
            _pos++;
            ch = Peek();
        } while (char.IsLetter(ch) || char.IsNumber(ch) || ch is '_' or '?' or '@');

        return _idBuilder.ToString();
    }


    private T DelegateOrError<T>(Func<T?> delegated, string expectation, T fallback = default!) where T : notnull
    {
        SkipWS();
        if (delegated() is not {} result)
        {
            Error($"Expected {expectation}");
            return fallback;
        }

        return result;
    }

    /// <summary>
    ///     Matches a string in single or double quotes.
    /// </summary>
    private string? AnyString()
    {
        SkipWS();
        var quoteType = Peek();

        if (quoteType is not '"' and not '\'')
            return null;

        _idBuilder.Clear();
        char ch = Next();

        while (ch != quoteType && ch != '\0')
        {
            _idBuilder.Append(ch);
            ch = Next();
        }

        _pos++; // Skip the quote end
        if (ch != quoteType) {
            Error("Unterminated string");
            return null;
        }

        return _idBuilder.ToString();
    }

    /// <see cref="Identifier"/>
    private int? Integer()
    {
        SkipWS();

        var sign = Match("-");
        var ch = Peek();
        if (!char.IsDigit(ch))
            return null;

        var number = 0;
        if (Match("0x")) {
            // Special case: if it is 0 followed by an "x", it's a hex number
            ch = char.ToLower(Peek());
            while (char.IsDigit(ch) || ch is >= 'a' and <= 'f')
            {
                number = 16 * number + (char.IsDigit(ch) ? ch - '0' : ch - 'a' + 10);
                ch = char.ToLower(Next());
            }
        } else {
            while (char.IsDigit(ch))
            {
                number = 10 * number + (ch - '0');
                ch = Next();
            }
        }

        return sign ? -number : number;
    }

    private float? Float()
    {
        SkipWS();
        if (Integer() is not { } integerPart)
            return null;

        var mark = _pos;
        if (!Match(".") || Integer() is not { } fractionalPart)
            return (float) integerPart;

        if (fractionalPart < 0) {
            Error("What the fuck are you on about?");
            fractionalPart = int.Abs(fractionalPart) * 10;
        }

        var fractLength = _pos - mark - 1; // This hacky way to get the length of the fractional part
        return integerPart + fractionalPart * float.Pow(0.1f, fractLength);
    }

    // Boilerplate because I can't be bothered to go generic here
    // I just wanna get over with this compiler so I can get to writing the real language
    private JumpType JumpTypeOrError()
    {
        SkipWS();
        if (Identifier() is not { } name || !Enum.TryParse<JumpType>(name, true, out var value))
        {
            Error("Expected a jump type");
            return JumpType.Equal; // Error recovery
        }

        return value;
    }

    private bool MatchOrError(string seq)
    {
        SkipWS();

        var success = Match(seq);
        if (!success)
            Error($"Expected {seq}");

        return success;
    }

    /// <summary>
    ///     Tries to match a given sequences. Returns true and advances on success.
    /// </summary>
    private bool Match(string seq, bool skipWS = true)
    {
        if (skipWS)
            SkipWS();

        var mark = _pos;
        var seqPos = 0;
        while (seqPos < seq.Length && Peek() == seq[seqPos])
        {
            seqPos++;
            _pos++;
        }

        if (seqPos == seq.Length)
            return true;

        _pos = mark;
        return false;
    }

    private void SkipWS()
    {
        while (Peek() is ' ' or '\t' or '\n' or '\r')
            _pos++;

        // Skip comments and recursively skip whitespace after them
        if (Match("//", false))
        {
            while (Peek() is not '\n' and not '\0')
                _pos++;
            SkipWS();
        } else if (Match("/*", false)) {
            while (!Match("*/", false) && Peek() is not '\0')
                _pos++;
            SkipWS();
        }
    }

    private void SkipUntilTerminator()
    {
        while (Peek() is not ';' and not '\0')
            _pos++;
    }

    /// <summary>Skips to and past the next closing bracket, or stops at a statement terminator.</summary>
    private void SkipToClosingBracket()
    {
        while (Peek() is not ']' and not ';' and not '\0')
            _pos++;

        if (Peek() == ']')
            _pos++;
    }

    /// <returns>Next char or '\0' if end of input. Advances one char forward.</returns>
    private char Next()
    {
        if (_pos < _input.Length)
            _pos++;
        return Peek();
    }

    /// <returns>Current char or '\0' if end of input.</returns>
    private char Peek() => _pos >= _input.Length ? '\0' : _input[_pos];

    private void Write(int value) => _output.Add(value);

    public override void Error(string message, int addr = -1)
    {
        if (addr == -1)
            addr = _pos;

        var (line, pos) = GetLineNumberAndPosAt(addr);
        _errors.Add($"[{line}:{pos}] {message}.");
        Errors = _errors;
    }

    /// <summary>Yields the thread if the compiler has read a lot of chars since the last yield; aborts the compilation if requested..</summary>
    private void YieldOrAbortIfNecessary()
    {
        _ct.ThrowIfCancellationRequested();

        if (_pos - _lastYield <= 50000) // arbitrary limit
            return;
        Thread.Yield();
        _lastYield = _pos;
    }

    private record struct Operand(DL Location, int Value, string? Label = null);

    private class Section(string name, int startAddress)
    {
        public string Name = name;
        public int StartAddress = startAddress;
    }

    private class Label(string name, int startAddress, Section? inSection)
    {
        public string Name = name;
        public int StartAddress = startAddress;
        public Section? inSection = inSection;
    }

}
