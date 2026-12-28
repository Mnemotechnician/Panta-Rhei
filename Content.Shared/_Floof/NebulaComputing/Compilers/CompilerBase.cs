using System.Threading;
using JetBrains.Annotations;


namespace Content.Shared._Floof.NebulaComputing.Compilers;


/// <summary>
///     Base class for all programming language compilers.
///     Compiler instances may be re-used: call <see cref="Reset"/> to clear any leftover state.
/// </summary>
/// <remarks>
///     In almost all cases, implementors of this class should be server side-only as some things required by compilers are forbidden in the client sandbox.
///     The only reason this class is in Content.Shared is so that it can be references in shared prototypes.
/// </remarks>
[ImplicitDataDefinitionForInheritors, UsedImplicitly(ImplicitUseTargetFlags.WithInheritors)]
public abstract partial class CompilerBase
{
    /// <summary>Errors produced by the last compilation, if any.</summary>
    public abstract List<string>? Errors { get; protected set; }

    /// <summary>Whether any errors have occured.</summary>
    public bool Errored => Errors is { Count: > 0 };

    /// <summary>
    ///     Compiles the given source code. Resets previous compiler state first. Implementors should call <see cref="Reset"/> before starting compilation.
    /// </summary>
    public abstract CompilationResult Compile(string source, CancellationToken ct);

    /// <summary>
    ///     Clears the compiler's state so that it can be re-used.
    /// </summary>
    public abstract void Reset();

    /// <summary>
    ///     Creates a copy of this compiler. The copy will be of the same class, but will NOT contain any data from the original.
    /// </summary>
    public abstract CompilerBase New();

    /// <summary>
    ///     Registers an error in the compiler's error list.
    /// </summary>
    public abstract void Error(string message, int addr = -1);
}


/// <summary>
///     The result of compiling source code into virtual CPU instructions.
/// </summary>
public record struct CompilationResult(bool Success, int[]? Code, uint EntryPoint)
{
    public static CompilationResult Failure => new(false, null, 0);
}
