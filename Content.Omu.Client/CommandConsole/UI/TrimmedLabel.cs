// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Text;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;

namespace Content.Omu.Client.CommandConsole.UI;

public sealed class TrimmedLabel : Label
{
    private const string Ellipsis = "…";
    private const int MaxLines = 2;

    private string _fullText = string.Empty;
    private float _fittedWidth = -1f;

    public TrimmedLabel()
    {
        ClipText = true;
    }

    public string FullText
    {
        get => _fullText;
        set
        {
            _fullText = value;
            _fittedWidth = -1f;
        }
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (MathHelper.CloseTo(PixelWidth, _fittedWidth) || !TryGetStyleProperty<Font>(StylePropertyFont, out var font))
            return;

        _fittedWidth = PixelWidth;
        Text = Fit(font, PixelWidth);
    }

    private string Fit(Font font, float width)
    {
        var lines = new List<string>();
        var line = string.Empty;
        foreach (var word in _fullText.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && Measure(font, candidate) > width)
            {
                lines.Add(line);
                line = word;
                continue;
            }

            line = candidate;
        }

        lines.Add(line);
        if (lines.Count > MaxLines)
        {
            var rest = string.Join(" ", lines.GetRange(MaxLines - 1, lines.Count - MaxLines + 1));
            lines = lines.GetRange(0, MaxLines - 1);
            lines.Add(rest);
        }

        for (var index = 0; index < lines.Count; index++)
        {
            lines[index] = Shorten(font, lines[index], width);
        }

        return string.Join('\n', lines);
    }

    private string Shorten(Font font, string text, float width)
    {
        if (Measure(font, text) <= width)
            return text;

        var room = width - Measure(font, Ellipsis);
        var builder = new StringBuilder();
        var used = 0f;
        foreach (var rune in text.EnumerateRunes())
        {
            var advance = Measure(font, rune.ToString());
            if (used + advance > room)
                break;

            builder.Append(rune.ToString());
            used += advance;
        }

        return builder.ToString().TrimEnd() + Ellipsis;
    }

    private float Measure(Font font, string text)
    {
        var width = 0f;
        foreach (var rune in text.EnumerateRunes())
        {
            if (font.TryGetCharMetrics(rune, UIScale, out var metrics))
                width += metrics.Advance;
        }

        return width;
    }
}
