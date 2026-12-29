using System.Numerics;
using System.Text;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;

namespace Content.Client._Floof.NebulaComputing.UI;

public sealed partial class CodeEditor
{
    private readonly HScrollBar _scrollBarX;
    private readonly VScrollBar _scrollBarY;
    private float _blinkTime;
    private bool _blinkOn = true;

    public float ComputedLineNumberPanelWidth => SpaceAdvance() * LineNumberLength + TextMargin;

    /// <summary>Measures the width of the given line up to a limit, non-inclusive with the last index.</summary>
    private float MeasureX(Font font, float scale, int firstIndex, int lastIndex, float startX = 0f)
    {
        var x = startX;
        var i = firstIndex;
        while (i < lastIndex)
        {
            var rune = DecodeRune(_text, i, out var len);
            if (font.TryGetCharMetrics(rune, scale, out var metrics))
                x += metrics.Advance;
            i += len;
        }

        return x;
    }

    private Font GetFont() => FontOverride ?? UserInterfaceManager.ThemeDefaults.DefaultFont;

    private float SpaceAdvance() =>
        GetFont().GetCharMetrics(new(' '), UIScale, true)?.Advance ?? 1f;

    private float MeasureLongestLine()
    {
        var max = 0f;
        for (int i = 0; i < _lineStarts.Count; i++)
        {
            var start = _lineStarts[i];
            var end = GetLineEnd(i);
            var length = MeasureX(GetFont(), UIScale, start, end, 0f);
            max = Math.Max(max, length);
        }

        return max;
    }

    private static Rune DecodeRune(string text, int index, out int length)
    {
        // DecodeFromUtf16 and similar methods are failing sandbox checks due to their return types
        if (!Rune.TryGetRuneAt(text, index, out var rune))
        {
            length = 1;
            return Rune.ReplacementChar;
        }
        length = rune.Utf16SequenceLength;
        return rune;
    }

    private void ResetBlink()
    {
        _blinkTime = 0;
        _blinkOn = true;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        _blinkTime += args.DeltaSeconds;
        if (_blinkTime >= BlinkPeriod)
        {
            _blinkTime -= BlinkPeriod;
            _blinkOn = !_blinkOn;
        }

        UpdateScrollRange();
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        var font = GetFont();
        var scale = UIScale;
        var lineHeight = font.GetLineHeight(scale);
        var ascent = font.GetAscent(scale);
        var scrollX = _scrollBarX.Value - TextMargin;
        var scrollY = _scrollBarY.Value - TextMargin;

        var left = -scrollX;
        if (LineNumbers)
            left += ComputedLineNumberPanelWidth;

        // Placeholder
        if (_text.Length == 0)
        {
            if (!string.IsNullOrEmpty(Placeholder))
            {
                var placeholderPos = new Vector2(0, -scrollY + ascent);
                handle.DrawString(font, placeholderPos, Placeholder, scale, PlaceholderColor);
            }
            DrawCaret();
            return;
        }

        // Actual text
        var firstLine = Math.Clamp((int)(scrollY / lineHeight), 0, _lineStarts.Count - 1);
        var lastLine = Math.Clamp((int)((scrollY + PixelHeight) / lineHeight), 0, _lineStarts.Count - 1);

        var selectionLower = SelectionLower;
        var selectionUpper = SelectionUpper;
        var spaceAdvance = SpaceAdvance();
        var textColorProvider = RuneColorProvider;
        var lineNumberColorProvider = new Func<int, Color>((_) => LineNumberColor);

        // We draw only those lines that are visible. However, we don't bother culling individual characters
        for (var line = firstLine; line <= lastLine; line++)
        {
            var lineStart = _lineStarts[line];
            var lineEnd = GetLineEnd(line);
            var top = -scrollY + line * lineHeight;
            var baseline = top + ascent;

            // Line number panel
            if (LineNumbers)
            {
                var lineNumberLeft = left - ComputedLineNumberPanelWidth;
                var lineNumberText = (line + 1).ToString();
                DrawCustomText(handle, lineNumberText, lineNumberLeft, baseline, 0, lineNumberText.Length, lineNumberColorProvider, font, scale);
            }

            // Sanity check so we dont crash the client
            if (lineEnd - lineStart + 1 > LineLengthHardCap)
            {
                handle.DrawString(font, new(left, top), "<line too long>", scale, PlaceholderColor);
                lineEnd = lineStart + LineLengthHardCap;
            }

            // Selection
            if (selectionLower < selectionUpper && selectionUpper > lineStart && selectionLower <= lineEnd)
            {
                var selStart = Math.Max(selectionLower, lineStart);
                var selEnd = Math.Min(selectionUpper, lineEnd);
                var x0 = MeasureX(font, scale, lineStart, selStart, left);
                var x1 = MeasureX(font, scale, lineStart, selEnd, left);

                if (selectionUpper > lineEnd)
                    x1 += spaceAdvance;

                handle.DrawRect(new(x0, top, x1, top + lineHeight), SelectionColor);
            }

            DrawCustomText(handle, _text, left, baseline, lineStart, lineEnd, textColorProvider, font, scale);
        }

        // Caret
        DrawCaret();

        void DrawCaret()
        {
            if (!HasKeyboardFocus() || !_blinkOn)
                return;

            var caretLine = GetLineIndex(_caret);
            var caretStart = _lineStarts[caretLine];
            var caretX = MeasureX(font, scale, caretStart, _caret, left);
            var caretTop = -scrollY + caretLine * lineHeight;

            handle.DrawRect(new(caretX, caretTop, caretX + 1, caretTop + lineHeight), CaretColor);
        }
    }

    private void DrawCustomText(DrawingHandleScreen handle, string text, float left, float baseline, int start, int end, Func<int, Color>? colorProvider, Font font, float scale)
    {
        var x = left;
        var i = start;
        while (i < end)
        {
            var rune = DecodeRune(text, i, out var len);
            // don't care for now, soft tabs are superior
            // if (rune.Value == '\t')
            // {
            //     x += spaceAdvance * (4 - i % 4); // Special case for tab
            //     i += rune.Utf16SequenceLength;
            //     continue;
            // }

            var color = colorProvider?.Invoke(i) ?? TextColor;
            x += font.DrawChar(handle, rune, new(x, baseline), scale, color);
            i += len;
        }
    }
}
