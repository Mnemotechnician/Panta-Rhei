using System.Numerics;
using System.Threading.Tasks;
using Content.Shared.Input;
using Robust.Client.UserInterface;
using Robust.Shared.Input;

namespace Content.Client._Floof.NebulaComputing.UI;

public sealed partial class CodeEditor
{
    private int _caret;
    private int _selectionStart;
    private float? _caretRememberedX;
    private bool _mouseSelecting;
    private Vector2 _lastMousePos;

    private int ShiftLeft(int index)
    {
        if (index <= 0)
            return 0;
        return index - 1;
    }

    private int ShiftRight(int index)
    {
        if (index >= _text.Length)
            return _text.Length;
        return index + 1;
    }

    private void SetCaret(int index, bool select, bool keepRememberedX = false)
    {
        _caret = Math.Clamp(index, 0, _text.Length);
        if (!select)
            _selectionStart = _caret;

        if (!keepRememberedX)
            _caretRememberedX = null;

        ResetBlink();
        EnsureCaretVisible();
    }

    /// <summary>Removes n characters starting at the specified one.</summary>
    private void RemoveAtIndex(int start, int count)
    {
        var text = string.Concat(_text.AsSpan(0, start), _text.AsSpan(start + count, _text.Length - start - count));
        var caret = _caret > start ? _caret - count : _caret;
        var selectionStart = _selectionStart == _caret ? caret : (_selectionStart > start ? _selectionStart - count : _selectionStart);

        SetTextInternal(text, caret, selectionStart);
        NotifyTextChanged();
    }

    private void InsertAtCaret(string insert)
    {
        if (!Editable)
            return;

        var lower = SelectionLower;
        var upper = SelectionUpper;
        var text = string.Concat(_text.AsSpan(0, lower), insert, _text.AsSpan(upper));
        var caret = lower + insert.Length;

        SetTextInternal(text, caret, caret);
        NotifyTextChanged();
    }

    private void DeleteSelection()
    {
        var lower = SelectionLower;
        var upper = SelectionUpper;
        if (lower == upper)
            return;

        SetTextInternal(string.Concat(_text.AsSpan(0, lower), _text.AsSpan(upper)), lower, lower);
        NotifyTextChanged();
    }

    private void DeleteBackwards()
    {
        if (!Editable)
            return;

        if (SelectionLength != 0)
        {
            DeleteSelection();
            return;
        }

        if (_caret == 0)
            return;

        var prev = ShiftLeft(_caret);
        SetTextInternal(string.Concat(_text.AsSpan(0, prev), _text.AsSpan(_caret)), prev, prev);
        NotifyTextChanged();
    }

    private void DeleteForwards()
    {
        if (!Editable)
            return;

        if (SelectionLength != 0)
        {
            DeleteSelection();
            return;
        }

        if (_caret == _text.Length)
            return;

        var next = ShiftRight(_caret);
        SetTextInternal(string.Concat(_text.AsSpan(0, _caret), _text.AsSpan(next)), _caret, _caret);
        NotifyTextChanged();
    }

    private void DeleteWordForwards()
    {
        if (!Editable)
            return;

        if (SelectionLength != 0)
        {
            DeleteSelection();
            return;
        }

        var end = NextWordIndex(_caret);
        if (end == _caret)
            return;

        SetTextInternal(string.Concat(_text.AsSpan(0, _caret), _text.AsSpan(end)), _caret, _caret);
        NotifyTextChanged();
    }

    private int NextWordIndex(int index)
    {
        // Skip all whitespace
        while (index < _text.Length && char.IsWhiteSpace(_text[index]))
            index++;

        // Skip all characters until a whitespace
        while (index < _text.Length && !char.IsWhiteSpace(_text[index]))
            index++;

        return index;
    }

    private int PrevWordIndex(int index)
    {
        // Skip all whitespace
        while (index > 0 && char.IsWhiteSpace(_text[index - 1]))
            index--;

        // Skip all characters until a whitespace
        while (index > 0 && !char.IsWhiteSpace(_text[index - 1]))
            index--;

        return index;
    }

    private void MoveCaretTo(int index, bool select)
    {
        SetCaret(index, select);
    }

    private void MoveCaretVertical(int direction, bool select)
    {
        // We need to move the cursor so that its distance from the start of the new line is exactly the same as its distance from the start of the initial line
        var font = GetFont();
        var scale = UIScale;

        // Initial line
        var line = GetLineIndex(_caret);
        var lineStart = _lineStarts[line];
        var lineEnd = GetLineEnd(line);

        _caretRememberedX ??= MeasureX(font, scale, lineStart, _caret);

        // New line
        var targetLine = Math.Clamp(line + direction, 0, _lineStarts.Count - 1);
        if (targetLine == line)
            return;
        var targetStart = _lineStarts[targetLine];
        var targetEnd = GetLineEnd(targetLine);
        var x = _caretRememberedX.Value;

        var curX = 0f;
        var i = targetStart;
        var target = targetEnd;
        while (i < targetEnd)
        {
            var rune = DecodeRune(_text, i, out var len);
            var advance = font.TryGetCharMetrics(rune, scale, out var metrics) ? metrics.Advance : 0;
            if (curX + advance > x)
            {
                target = x - curX < curX + advance - x ? i : i + len;
                break;
            }

            curX += advance;
            i += len;
        }

        SetCaret(target, select, keepRememberedX: true);
    }

    private int GetIndexAtPos(Vector2 position)
    {
        var font = GetFont();
        var scale = UIScale;
        var lineHeight = font.GetLineHeight(scale);

        var y = position.Y * scale + _scrollBarY.Value;
        var line = Math.Clamp((int)(y / lineHeight), 0, _lineStarts.Count - 1);
        var lineStart = _lineStarts[line];
        var lineEnd = GetLineEnd(line);

        var x = position.X * scale + _scrollBarX.Value;
        var curX = 0f;
        var i = lineStart;

        if (LineNumbers)
            x -= ComputedLineNumberPanelWidth;

        while (i < lineEnd)
        {
            var rune = DecodeRune(_text, i, out var len);
            var advance = font.TryGetCharMetrics(rune, scale, out var metrics) ? metrics.Advance : 0;
            if (curX + advance > x)
                return x - curX < curX + advance - x ? i : i + len;

            curX += advance;
            i += len;
        }

        return lineEnd;
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        // Overrides
        var function = args.Function;
        if (args.Function == EngineKeyFunctions.TextTabComplete)
        {
            // Tab
            var indent = SoftTabs ? new(' ', SoftTabWidth) : "\t";
            InsertAtCaret(indent);
            args.Handle();
        }
        else if (args.Function == ContentKeyFunctions.TabCancel)
        {
            // Shift-tab
            var line = GetLineIndex(_caret);
            var lineStart = _lineStarts[line];
            var lineEnd = GetLineEnd(line); // points to line ending or EOF
            if (lineEnd - lineStart < SoftTabWidth)
                return;

            // This will still trigger in case of
            var eligibleIndent = 0;
            while (eligibleIndent < SoftTabWidth && _text[lineStart + eligibleIndent] == ' ')
                eligibleIndent++;

            if (eligibleIndent > 0)
                RemoveAtIndex(lineStart, eligibleIndent);

            args.Handle();
        }
        else if (args.Function == EngineKeyFunctions.TextNewline)
        {
            // Preserve indentation on newline
            var line = GetLineIndex(_caret);
            var lineStart = _lineStarts[line];
            var indentLength = 0;
            while (lineStart + indentLength < _text.Length && _text[lineStart + indentLength] == ' ')
                indentLength++;

            InsertAtCaret('\n' + new string(' ', indentLength));
            args.Handle();
        }

        base.KeyBindDown(args);
        if (args.Handled)
            return;

        // Special functions
        if (function == EngineKeyFunctions.TextCursorLeft || function == EngineKeyFunctions.TextCursorSelectLeft)
        {
            var select = function == EngineKeyFunctions.TextCursorSelectLeft;
            if (!select && SelectionLength != 0)
                MoveCaretTo(SelectionLower, false);
            else
                MoveCaretTo(ShiftLeft(_caret), select);

            args.Handle();
        }
        else if (function == EngineKeyFunctions.TextCursorRight || function == EngineKeyFunctions.TextCursorSelectRight)
        {
            var select = function == EngineKeyFunctions.TextCursorSelectRight;
            if (!select && SelectionLength != 0)
                MoveCaretTo(SelectionUpper, false);
            else
                MoveCaretTo(ShiftRight(_caret), select);

            args.Handle();
        }
        else if (function == EngineKeyFunctions.TextCursorUp || function == EngineKeyFunctions.TextCursorSelectUp)
        {
            if (SelectionLength != 0 && function == EngineKeyFunctions.TextCursorUp)
            {
                _caretRememberedX = null;
                SetCaret(SelectionLower, false);
            }
            else
                MoveCaretVertical(-1, function == EngineKeyFunctions.TextCursorSelectUp);

            args.Handle();
        }
        else if (function == EngineKeyFunctions.TextCursorDown || function == EngineKeyFunctions.TextCursorSelectDown)
        {
            if (SelectionLength != 0 && function == EngineKeyFunctions.TextCursorDown)
            {
                _caretRememberedX = null;
                SetCaret(SelectionUpper, false);
            }
            else
                MoveCaretVertical(1, function == EngineKeyFunctions.TextCursorSelectDown);

            args.Handle();
        }
        else if (function == EngineKeyFunctions.TextCursorWordLeft || function == EngineKeyFunctions.TextCursorSelectWordLeft)
        {
            MoveCaretTo(PrevWordIndex(_caret), function == EngineKeyFunctions.TextCursorSelectWordLeft);
            args.Handle();
        }
        else if (function == EngineKeyFunctions.TextCursorWordRight || function == EngineKeyFunctions.TextCursorSelectWordRight)
        {
            MoveCaretTo(NextWordIndex(_caret), function == EngineKeyFunctions.TextCursorSelectWordRight);
            args.Handle();
        }
        else if (function == EngineKeyFunctions.TextCursorBegin || function == EngineKeyFunctions.TextCursorSelectBegin)
        {
            var line = GetLineIndex(_caret);
            MoveCaretTo(_lineStarts[line], function == EngineKeyFunctions.TextCursorSelectBegin);
            args.Handle();
        }
        else if (function == EngineKeyFunctions.TextCursorEnd || function == EngineKeyFunctions.TextCursorSelectEnd)
        {
            var line = GetLineIndex(_caret);
            MoveCaretTo(GetLineEnd(line), function == EngineKeyFunctions.TextCursorSelectEnd);
            args.Handle();
        }
        else if (function == EngineKeyFunctions.TextBackspace)
        {
            DeleteBackwards();
            args.Handle();
        }
        else if (function == EngineKeyFunctions.TextDelete)
        {
            DeleteForwards();
            args.Handle();
        }
        else if (function == EngineKeyFunctions.TextWordDelete)
        {
            DeleteWordForwards();
            args.Handle();
        }
        else if (function == EngineKeyFunctions.TextNewline)
        {
            InsertAtCaret("\n");
            args.Handle();
        }
        else if (function == EngineKeyFunctions.TextSelectAll)
        {
            _selectionStart = 0;
            SetCaret(_text.Length, select: true);
            args.Handle();
        }
        else if (function == EngineKeyFunctions.TextCopy)
        {
            CopySelection();
            args.Handle();
        }
        else if (function == EngineKeyFunctions.TextCut)
        {
            if (CopySelection())
                InsertAtCaret(string.Empty);
            args.Handle();
        }
        else if (function == EngineKeyFunctions.TextPaste)
        {
            if (Editable)
            {
                Task.Run(async () =>
                {
                    var text = await _clipboard.GetText();
                    InsertAtCaret(text);
                });
            }

            args.Handle();
        }
        else if (function == EngineKeyFunctions.UIClick || function == EngineKeyFunctions.TextCursorSelect)
        {
            _mouseSelecting = true;
            _lastMousePos = args.RelativePosition;

            var index = GetIndexAtPos(args.RelativePosition);
            if (function == EngineKeyFunctions.UIClick)
                SetCaret(index, select: false);
            else
                SetCaret(index, select: true);

            args.Handle();
        }
        // This one is used to close the window
        // else if (function == EngineKeyFunctions.TextReleaseFocus)
        // {
        //     ReleaseKeyboardFocus();
        //     args.Handle();
        // }
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        if (args.Function == EngineKeyFunctions.UIClick || args.Function == EngineKeyFunctions.TextCursorSelect)
            _mouseSelecting = false;
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        _lastMousePos = args.RelativePosition;
        if (!_mouseSelecting)
            return;

        SetCaret(GetIndexAtPos(_lastMousePos), select: true);
    }

    protected override void MouseWheel(GUIMouseWheelEventArgs args)
    {
        if (MathHelper.CloseToPercent(0, args.Delta.Y) && MathHelper.CloseToPercent(0, args.Delta.X))
            return;

        var scrollSpeedX = SpaceAdvance();
        _scrollBarX.ValueTarget += scrollSpeedX * args.Delta.X;

        var scrollSpeedY = GetFont().GetLineHeight(UIScale);
        _scrollBarY.ValueTarget -= scrollSpeedY * args.Delta.Y;
    }

    protected override void TextEntered(GUITextEnteredEventArgs args)
    {
        if (!Editable)
            return;

        // Tabs are normally handled by KeybindDown, but still.
        var sanitized = args.Text;
        if (SoftTabs)
        {
            var tabReplacement = new string(' ', SoftTabWidth);
            sanitized = args.Text.Replace("\t", tabReplacement);
        }

        InsertAtCaret(sanitized);
    }

    private bool CopySelection()
    {
        if (SelectionLength == 0)
            return false;

        var text = _text.Substring(SelectionLower, SelectionLength);
        if (text.Length != 0)
            _clipboard.SetText(text);

        return true;
    }

    protected override void KeyboardFocusEntered()
    {
        base.KeyboardFocusEntered();

        ResetBlink();
        Root?.Window?.TextInputStart();
    }

    protected override void KeyboardFocusExited()
    {
        base.KeyboardFocusExited();
        Root?.Window?.TextInputStop();
    }
}
