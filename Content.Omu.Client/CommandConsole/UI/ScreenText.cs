// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Linq;
using System.Numerics;
using System.Text;
using Content.Client.Resources;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Omu.Client.CommandConsole.UI;

public sealed class ScreenText : RichTextLabel
{
    private const float CharactersPerSecond = 900f;
    private const float BlinkSeconds = 0.5f;
    private const int MinimumColumns = 16;
    private const float FramePadding = 36f;
    private const float BeepSeconds = 0.08f;

    private readonly Font _font;
    private List<(string Text, Color Color)> _parts = new();
    private List<(string Text, Color Color)> _wrapped = new();
    private Control? _frame;
    private float _framePadding = FramePadding;
    private readonly List<(int Line, int Column)> _positions = new();
    private int _cursorFromEnd;
    private int _columns;
    private int _total;
    private float _shown;
    private float _blink;
    private float _beepIn;
    private bool _cursorOn = true;
    private int _cursorLine;
    private int _cursorColumn;
    private readonly List<(int Line, int Column, char Character)> _inverse = new();

    public event Action? OnColumnsChanged;

    public ScreenText()
    {
        SetOnlyStyleClass(CommandConsoleSheetlet.StyleClassScreenText);
        VerticalAlignment = VAlignment.Top;
        _font = IoCManager.Resolve<IResourceCache>().GetFont(CommandConsoleSheetlet.ScreenFont, 11);
    }

    public int Columns => _columns > 0 ? _columns : 42;

    public Color Accent { get; set; } = CommandConsoleColors.Phosphor;

    public bool CursorShown { get; set; } = true;

    public int CursorFromEnd
    {
        set
        {
            if (_cursorFromEnd == value)
                return;

            _cursorFromEnd = value;
            _cursorOn = true;
            _blink = 0f;
            Render();
        }
    }

    public void FitTo(Control frame, float padding = FramePadding)
    {
        _frame = frame;
        _framePadding = padding;
    }

    public void Show(List<(string Text, Color Color)> parts, bool typeOut)
    {
        var typing = _shown < _total;
        _parts = parts;
        Wrap();
        _shown = typeOut ? 0 : typing ? MathF.Min(_shown, _total) : _total;
        if (typeOut)
            _beepIn = 0f;

        Render();
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        return new Vector2(0, base.MeasureOverride(availableSize).Y);
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (_frame != null && _font.TryGetCharMetrics(new Rune('M'), 1f, out var metrics) && metrics.Advance > 0)
        {
            var columns = Math.Max(MinimumColumns, (int) ((_frame.Size.X - _framePadding) / metrics.Advance));
            if (columns != _columns)
            {
                _columns = columns;
                OnColumnsChanged?.Invoke();
                Wrap();
                Render();
            }
        }

        _blink += args.DeltaSeconds;
        if (_blink >= BlinkSeconds)
        {
            _blink -= BlinkSeconds;
            _cursorOn = !_cursorOn;
        }

        if (_shown >= _total)
            return;

        _beepIn -= args.DeltaSeconds;
        if (_beepIn <= 0f)
        {
            CommandConsoleSounds.Play(CommandConsoleSounds.Key);
            _beepIn = BeepSeconds;
        }

        _shown = MathF.Min(_total, _shown + args.DeltaSeconds * CharactersPerSecond);
        Render();
    }

    // UI code. woe upon ye who enter here. this makes sure the cursor and inverse highlight effects wind up in the
    // correct spots
    private void Wrap()
    {
        var output = new List<(char Character, Color Color, int Source)>();
        var line = new List<(char Character, Color Color, int Source)>();
        var source = 0;
        foreach (var (text, color) in _parts)
        {
            foreach (var character in text)
            {
                var entry = (character, color, source++);
                if (character == '\n')
                {
                    FlushLine(line, output);
                    output.Add(entry);
                    continue;
                }

                line.Add(entry);
            }
        }

        FlushLine(line, output);

        _positions.Clear();
        _wrapped = new List<(string, Color)>();
        var builder = new StringBuilder();
        Color? current = null;
        var row = 0;
        var column = 0;
        foreach (var (character, color, from) in output)
        {
            if (from >= 0)
                _positions.Add((row, column));

            if (character == '\n')
            {
                row++;
                column = 0;
            }
            else
            {
                column++;
            }

            if (current != null && current != color)
            {
                _wrapped.Add((builder.ToString(), current.Value));
                builder.Clear();
            }

            current = color;
            builder.Append(character);
        }

        if (current != null)
            _wrapped.Add((builder.ToString(), current.Value));

        _total = _wrapped.Sum(part => part.Text.Length);
    }

    private void FlushLine(List<(char Character, Color Color, int Source)> line,
        List<(char Character, Color Color, int Source)> output)
    {
        var start = 0;
        while (line.Count - start > Columns)
        {
            var end = start + Columns;
            var breakAt = end;
            for (var index = end; index > start; index--)
            {
                if (line[index].Character != ' ')
                    continue;

                breakAt = index;
                break;
            }

            for (var index = start; index < breakAt; index++)
            {
                output.Add(line[index]);
            }

            var dropsSpace = line[breakAt].Character == ' ';
            output.Add(('\n', line[Math.Max(start, breakAt - 1)].Color, dropsSpace ? line[breakAt].Source : -1));
            start = dropsSpace ? breakAt + 1 : breakAt;
        }

        for (var index = start; index < line.Count; index++)
        {
            output.Add(line[index]);
        }

        line.Clear();
    }

    private void Render()
    {
        var message = new FormattedMessage();
        var left = (int) _shown;
        _cursorLine = 0;
        _cursorColumn = 0;
        _inverse.Clear();
        foreach (var (text, color) in _wrapped)
        {
            if (left <= 0)
                break;

            var shown = text.Length <= left ? text : text[..left];
            left -= shown.Length;
            message.PushColor(color);
            message.AddText(shown);
            message.Pop();

            foreach (var character in shown)
            {
                if (character == '\n')
                {
                    _cursorLine++;
                    _cursorColumn = 0;
                }
                else
                {
                    if (color == CommandConsoleColors.Inverse)
                        _inverse.Add((_cursorLine, _cursorColumn, character));

                    _cursorColumn++;
                }
            }
        }

        message.AddText(" ");
        SetMessage(message);

        if (_cursorFromEnd > 0 && _shown >= _total && _positions.Count > 0)
            (_cursorLine, _cursorColumn) = _positions[Math.Max(0, _positions.Count - _cursorFromEnd)];
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        if (!_font.TryGetCharMetrics(new Rune('M'), UIScale, out var metrics))
        {
            base.Draw(handle);
            return;
        }

        var lineHeight = _font.GetLineHeight(UIScale);
        foreach (var (line, column, _) in _inverse)
        {
            handle.DrawRect(Cell(line, column, metrics.Advance, lineHeight), Accent);
        }

        base.Draw(handle);

        var thicken = new Vector2(MathF.Round(UIScale), 0f);
        foreach (var (line, column, character) in _inverse)
        {
            var at = new Vector2(column * metrics.Advance, line * lineHeight) + thicken;
            handle.DrawString(_font, at, character.ToString(), UIScale, CommandConsoleColors.Inverse);
        }

        if (!CursorShown || !_cursorOn && _shown >= _total || _inverse.Any(cell => cell.Line == _cursorLine))
            return;

        handle.DrawRect(Cell(_cursorLine, _cursorColumn, metrics.Advance, lineHeight), Accent);
    }

    private static UIBox2 Cell(int line, int column, float advance, float lineHeight)
    {
        return UIBox2.FromDimensions(column * advance, line * lineHeight, advance + 1, lineHeight);
    }
}
