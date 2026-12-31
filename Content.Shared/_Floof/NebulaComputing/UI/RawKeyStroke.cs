using Robust.Shared.Serialization;

namespace Content.Shared._Floof.NebulaComputing.UI;

/// <summary>
///     Represents a raw keystroke sent while interacting with the computer. We simulate a 109-key layout with 3 modifiers and QWERTY layout.
///     For the sake of compatibility, each key is encoded as (128 * group + index_in_group), with bitwise modifiers:
///     +2048 for shift, +4096 for ctrl, + 8192 for alt. This allows for up to 16 groups, with up to 128 keys in each group.
///     Resulting layout (right-to-left): 7 bits code, 4 bits group, then the modifier bits.
///
///     Modifier keys are never sent alone.
/// </summary>
[Serializable, NetSerializable]
public struct RawKeyStroke
{
    public byte Code;
    public KeyGroup Group;
    public Modifier Modifiers;

    public RawKeyStroke(byte code, KeyGroup group, bool shift, bool control, bool alt)
        : this(code, group, (Modifier)((shift ? 1 : 0) + (control ? 2 : 0) + (alt ? 4 : 0))) {}

    public RawKeyStroke(byte code, KeyGroup group, Modifier modifiers)
    {
        Code = code;
        Group = group;
        Modifiers = modifiers;
    }

    public int EffectiveScanCode => Code + ((int)Group << 7) + ((int)Modifiers << 11);

    public static RawKeyStroke FromScanCode(int scanCode)
    {
        var code = scanCode % 128;
        scanCode /= 128;
        var group = (scanCode % 16);
        scanCode /= 16;
        var mods = (scanCode & 0x7);
        return new((byte) code, (KeyGroup) group, (Modifier) mods);
    }

    [Flags]
    public enum Modifier : byte
    {
        None = 0,
        Shift = 1,
        Control = 2,
        Alt = 4,
        All = Shift | Control | Alt,
    };

    public enum KeyGroup : byte
    {
        /// <summary>ASCII characters in their regular order, see <see cref="AsciiGroupCharacters"/>.</summary>
        Ascii = 0,

        /// <summary>
        ///     Control, functional, and special keys in this order (same order as Keyboard.Key in Robust.Client). <see cref="ControlGroupCharacters"/></summary>
        Control = 1,
    }

    public enum AsciiGroupCharacters : byte
    {
        // Each character is documented as follows: 'character / character_with_shift'
        // Code is the ASCII value of the unshifted character
        Space = 0x20, // space/space
        Apostrophe = 0x27, // '/"
        Comma = 0x2C, // ,/<
        Minus = 0x2D, // -/_
        Period = 0x2E, // ./>
        Slash = 0x2F, // //?
        Num0 = 0x30, // 0/)
        Num1 = 0x31, // 1/!
        Num2 = 0x32, // 2/@
        Num3 = 0x33, // 3/#
        Num4 = 0x34, // 4/$
        Num5 = 0x35, // 5/%
        Num6 = 0x36, // 6/^
        Num7 = 0x37, // 7/&
        Num8 = 0x38, // 8/*
        Num9 = 0x39, // 9/(
        SemiColon = 0x3B, // ;/:
        Equal = 0x3D, // =/+
        LBracket = 0x5B, // [ /{
        BackSlash = 0x5C, // \ /|
        RBracket = 0x5D, // ] /}
        Tilde = 0x60, // ` /~
        A = 0x61, // a/A
        B = 0x62, // b/B
        C = 0x63, // c/C
        D = 0x64, // d/D
        E = 0x65, // e/E
        F = 0x66, // f/F
        G = 0x67, // g/G
        H = 0x68, // h/H
        I = 0x69, // i/I
        J = 0x6A, // j/J
        K = 0x6B, // k/K
        L = 0x6C, // l/L
        M = 0x6D, // m/M
        N = 0x6E, // n/N
        O = 0x6F, // o/O
        P = 0x70, // p/P
        Q = 0x71, // q/Q
        R = 0x72, // r/R
        S = 0x73, // s/S
        T = 0x74, // t/T
        U = 0x75, // u/U
        V = 0x76, // v/V
        W = 0x77, // w/W
        X = 0x78, // x/X
        Y = 0x79, // y/Y
        Z = 0x7A, // z/Z
    }

    /// <remarks>Names here must stay the same as in Keyboard.Key so string conversion can succeed.</remarks>
    public enum ControlGroupCharacters : byte
    {
        Return = 0,
        NumpadEnter = 1,
        BackSpace = 2,
        Tab = 3,
        PageUp = 4,
        PageDown = 5,
        End = 6,
        Home = 7,
        Insert = 8,
        Delete = 9,
        Minus = 10,
        NumpadAdd = 11,
        NumpadSubtract = 12,
        NumpadDivide = 13,
        NumpadMultiply = 14,
        NumpadDecimal = 15,
        Left = 16,
        Right = 17,
        Up = 18,
        Down = 19,
        F1 = 20,
        F2 = 21,
        F3 = 22,
        F4 = 23,
        F5 = 24,
        F6 = 25,
        F7 = 26,
        F8 = 27,
        F9 = 28,
        F10 = 29,
        F11 = 30,
        F12 = 31,
    }
}
