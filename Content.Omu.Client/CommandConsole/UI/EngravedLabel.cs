// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Numerics;
using System.Text;
using Content.Client.Resources;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;

namespace Content.Omu.Client.CommandConsole.UI;

public sealed class EngravedLabel : Control
{
    internal const string FontPath = "/Fonts/NotoSans/NotoSans-Bold.ttf";

    [Dependency] private readonly IResourceCache _cache = default!;

    private Font _font;
    private int _fontSize = 8;
    private float _tracking = 0.14f;
    private string _text = string.Empty;
    private Color _color = CommandConsoleColors.Engraved;
    private readonly List<string> _lines = new();

    public EngravedLabel()
    {
        IoCManager.InjectDependencies(this);
        _font = _cache.GetFont(FontPath, _fontSize);
        MouseFilter = MouseFilterMode.Ignore;
        VerticalAlignment = VAlignment.Center;
        HorizontalAlignment = HAlignment.Left;
    }

    public string Text
    {
        get => _text;
        set
        {
            _text = value.ToUpperInvariant();
            InvalidateMeasure();
        }
    }

    public bool Gold
    {
        set => _color = value ? CommandConsoleColors.Gold : CommandConsoleColors.Engraved;
    }

    public Color FontColor
    {
        set => _color = value;
    }

    public int FontSize
    {
        set
        {
            _fontSize = value;
            _font = _cache.GetFont(FontPath, value);
            InvalidateMeasure();
        }
    }

    public float Tracking
    {
        set
        {
            _tracking = value;
            InvalidateMeasure();
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        _lines.Clear();
        foreach (var paragraph in _text.Split('\n'))
        {
            var line = string.Empty;
            foreach (var word in paragraph.Split(' '))
            {
                var candidate = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && TextWidth(candidate, 1f) > availableSize.X)
                {
                    _lines.Add(line);
                    line = word;
                    continue;
                }

                line = candidate;
            }

            _lines.Add(line);
        }

        var width = 0f;
        foreach (var entry in _lines)
        {
            width = MathF.Max(width, TextWidth(entry, 1f));
        }

        return new Vector2(width, _lines.Count * (_font.GetLineHeight(1f) + 1));
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var lineHeight = MathF.Min((_font.GetLineHeight(1f) + 1) * UIScale, PixelSize.Y / Math.Max(1, _lines.Count));
        var shadow = MathF.Round(UIScale);
        var capTop = 0f;
        if (_font.TryGetCharMetrics(new Rune('H'), UIScale, out var cap))
        {
            var top = _font.GetAscent(UIScale) - cap.BearingY;
            capTop = MathF.Round((lineHeight - cap.Height) / 2f - top);
        }

        for (var index = 0; index < _lines.Count; index++)
        {
            var text = _lines[index];
            var x = HorizontalAlignment switch
            {
                HAlignment.Center => (PixelSize.X - TextWidth(text, UIScale)) / 2f,
                HAlignment.Right => PixelSize.X - TextWidth(text, UIScale),
                _ => 0f,
            };
            var y = index * lineHeight + capTop;
            foreach (var rune in text.EnumerateRunes())
            {
                var glyph = rune.ToString();
                var at = new Vector2(MathF.Round(x), MathF.Round(y));
                handle.DrawString(_font, at + new Vector2(0f, shadow), glyph, UIScale, Color.Black);
                handle.DrawString(_font, at, glyph, UIScale, _color);
                x += Advance(rune, UIScale) + Gap(UIScale);
            }
        }
    }

    private float TextWidth(string text, float scale)
    {
        var width = 0f;
        var count = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            width += Advance(rune, scale);
            count++;
        }

        return width + Math.Max(0, count - 1) * Gap(scale);
    }

    private float Gap(float scale)
    {
        return MathF.Round(_tracking * _fontSize * scale);
    }

    private float Advance(Rune rune, float scale)
    {
        return _font.TryGetCharMetrics(rune, scale, out var metrics) ? metrics.Advance : 0f;
    }
}
