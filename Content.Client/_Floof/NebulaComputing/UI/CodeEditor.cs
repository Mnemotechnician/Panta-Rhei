using System.Numerics;
using System.Text;
using System.Threading.Tasks;
using Content.Shared.Input;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Input;
using Robust.Shared.Timing;

namespace Content.Client._Floof.NebulaComputing.UI;

/// <summary>
///     Code editor with basic UTF-8 support, per-character syntax coloring and basic code editing actions.
///     Doesn't support soft line wrap.
/// </summary>
/// <remarks>Heavily inspired by <see cref="TextEdit"/>, which cannot be modified nor extended due to sandbox stupidity.</remarks>
public sealed partial class CodeEditor : Control
{
    [Dependency] private readonly IClipboardManager _clipboard = null!;

    /// <summary>Caret blink period</summary>
    private const float BlinkPeriod = 1.0f;
    /// <summary>Text indices where new lines begin. One always begins at index 0.</summary>
    private readonly List<int> _lineStarts = new() { 0 };
    private string _text = string.Empty;

    public event Action? OnTextChanged;

    /// <summary>
    /// Per-character color override, indexed by UTF-8 offset into <see cref="Text"/>.
    /// </summary>
    public Func<int, Color>? RuneColorProvider { get; set; }

    public Font? FontOverride { get; set; }
    public Color TextColor { get; set; } = Color.White;
    public Color CaretColor { get; set; } = Color.White;
    public Color SelectionColor { get; set; } = Color.CornflowerBlue.WithAlpha(0.25f);
    public Color LineNumberColor { get; set; } = Color.FromHex("#808080");
    public Color PlaceholderColor { get; set; } = Color.FromHex("#7A7A7A");

    public string? Placeholder { get; set; }

    public bool Editable { get; set; } = true;

    /// <summary>If true, this control will skip measuring itself and report its desired size as (0, 0), allowing constraint-based sizing.</summary>
    public bool SkipMeasurement { get; set; } = false;

    /// <summary>Replace tabs with spaces?</summary>
    public bool SoftTabs { get; set; } = true;
    public int SoftTabWidth { get; set; } = 2;

    /// <summary>Render line numbers?</summary>
    public bool LineNumbers { get; set; } = true;
    public float LineNumberLength { get; set; } = 5;
    /// <summary>If true, <see cref="LineNumberLength"/> is computed automatically.</summary>
    public bool AutoLineNumberLength { get; set; } = true;

    public float TextMargin { get; set; } = 2f;
    public int LineLengthHardCap { get; set; } = 2048;

    public CodeEditor()
    {
        IoCManager.InjectDependencies(this);

        AddChild(_scrollBarX = new()
        {
            VerticalAlignment = VAlignment.Bottom,
        });
        AddChild(_scrollBarY = new()
        {
            HorizontalAlignment = HAlignment.Right,
        });

        CanKeyboardFocus = true;
        KeyboardFocusOnClick = true;
        MouseFilter = MouseFilterMode.Stop;
        DefaultCursorShape = CursorShape.IBeam;
        RectClipContent = true;

        NotifyTextChanged();
    }

    public string Text
    {
        get => _text;
        set
        {
            var caret = Math.Clamp(_caret, 0, value.Length);
            SetTextInternal(value, caret, caret);
        }
    }

    public int CaretIndex
    {
        get => _caret;
        set => SetCaret(Math.Clamp(value, 0, _text.Length), select: false);
    }

    public int SelectionLower => Math.Min(_caret, _selectionStart);
    public int SelectionUpper => Math.Max(_caret, _selectionStart);
    public int SelectionLength => SelectionUpper - SelectionLower;

    private void SetTextInternal(string text, int caret, int selectionStart)
    {
        _text = text;
        RebuildLineStarts();

        _caret = Math.Clamp(caret, 0, text.Length);
        _selectionStart = Math.Clamp(selectionStart, 0, text.Length);
        _caretRememberedX = null;

        if (AutoLineNumberLength)
            LineNumberLength = _lineStarts.Count <= 1 ? 1 : ((int) Math.Log10(_lineStarts.Count) + 1);

        ResetBlink();
        EnsureCaretVisible();
        UpdateScrollRange();
    }

    private void UpdateScrollRange()
    {
        var maxWidth = MeasureLongestLine();
        _scrollBarX.Page = PixelWidth;
        _scrollBarX.MaxValue = Math.Max(PixelWidth, maxWidth);
        _scrollBarX.Visible = PixelWidth < maxWidth;

        var totalHeight = GetFont().GetLineHeight(UIScale) * _lineStarts.Count;
        _scrollBarY.Page = PixelHeight;
        _scrollBarY.MaxValue = Math.Max(PixelHeight, totalHeight);
        _scrollBarY.Visible = PixelHeight < totalHeight;

        // Add a margin to both scrollbars so they dont overlap
        var scrollbarThickness = _scrollBarX.Height;
        _scrollBarX.Margin = new(0, 0, scrollbarThickness, 0);
        _scrollBarY.Margin = new(0, 0, 0, scrollbarThickness);
    }

    private void RebuildLineStarts()
    {
        _lineStarts.Clear();
        _lineStarts.Add(0);
        for (var i = 0; i < _text.Length; i++)
        {
            if (_text[i] == '\n')
                _lineStarts.Add(i + 1);
        }
    }

    private void NotifyTextChanged()
    {
        UpdateScrollRange();
        EnsureCaretVisible();
        OnTextChanged?.Invoke();
        InvalidateMeasure();
    }

    /// <summary>Returns the index at which the given line ends, inclusive. In many cases it will be the index of a newline character, or the EOF.</summary>
    private int GetLineEnd(int line)
    {
        return line < _lineStarts.Count - 1 ? _lineStarts[line + 1] - 1 : _text.Length;
    }

    /// <summary>Returns the line of the given character using binary search.</summary>
    private int GetLineIndex(int index)
    {
        var lo = 0;
        var hi = _lineStarts.Count - 1;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            if (_lineStarts[mid] <= index)
                lo = mid;
            else
                hi = mid - 1;
        }
        return lo;
    }

    private void EnsureCaretVisible()
    {
        var lineHeight = GetFont().GetLineHeight(UIScale);
        var line = GetLineIndex(_caret);
        var top = line * lineHeight;
        var bottom = top + lineHeight;

        var viewTop = _scrollBarY.Value;
        var viewBottom = viewTop + PixelHeight;

        if (top < viewTop)
            _scrollBarY.ValueTarget = top;
        else if (bottom > viewBottom)
            _scrollBarY.ValueTarget = bottom - PixelHeight;
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        if (SkipMeasurement)
            return new(0, 0);

        var width = MeasureLongestLine();
        var height = (float) GetFont().GetLineHeight(UIScale) * _lineStarts.Count;

        width += TextMargin;
        height += TextMargin;

        if (LineNumbers)
            width += ComputedLineNumberPanelWidth + TextMargin;

        // MeasureCore expects size in virtual pixels. Interestingly enough, we cannot just compute and return everything at UiScale=1,
        // because FontManager will truncate resulting font sizes to nearest integers and cause rounding errors.
        return new(width / UIScale, height / UIScale);
    }
}
