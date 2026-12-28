using System.Runtime.InteropServices;


namespace Content.Server._Floof.NebulaComputing.VirtualCPU.Cpu;

/// <summary>
///    A 4-byte register whose value can be interpreted as 32-bit integer, 32-bit float, or a character.
/// </summary>
[StructLayout(LayoutKind.Explicit)]
public struct CpuMemoryCell
{
    public static CpuMemoryCell Zero => new();
    public static CpuMemoryCell One => FromInt32(1);

    [FieldOffset(0)]
    public uint UInt32;

    [FieldOffset(0)]
    public int Int32;

    [FieldOffset(0)]
    public float Single;

    /// The bits 0..7 of this memory cell
    [FieldOffset(0)] public byte Byte1;
    /// The bits 8..15 of this memory cell
    [FieldOffset(1)] public byte Byte2;
    /// The bits 16..23 of this memory cell
    [FieldOffset(2)] public byte Byte3;
    /// The bits 23..31 of this memory cell
    [FieldOffset(3)] public byte Byte4;

    /// The bits 0..15 of this memory cell
    [FieldOffset(0)] public short Low;
    /// The bits 8..23 of this memory cell
    [FieldOffset(1)] public short Middle;
    /// The bits 16..31 of this memory cell
    [FieldOffset(2)] public short High;

    /// <remarks>Use with caution, may lose some bits of data.</remarks>
    public char Char => (char) Int32;

    public CpuInstructionCell Instruction => CpuInstructionCell.FromUInt32(UInt32);

    static CpuMemoryCell()
    {
        var size = Marshal.SizeOf<CpuMemoryCell>();
        var size2 = Marshal.SizeOf<CpuInstructionCell>();
        if (size != sizeof(int) || size2 != size)
            Logger.Error("CPU memory cell size constraint is violated. This lead to undefined behavior and may crash the game.");
    }

    public static CpuMemoryCell FromUInt32(uint x) => new() { UInt32 = x };

    public static CpuMemoryCell FromInt32(int x) => new() { Int32 = x };

    public static CpuMemoryCell FromSingle(float x) => new() { Single = x };

    /// <remarks>Use with caution, may lose some bits of data.</remarks>
    public static CpuMemoryCell FromChar(char x) => new() { Int32 = x };

    // Mostly for debugging via VV
    public override string ToString() => $"{Int32:x8} | c {Char} | f {Single}";
}
