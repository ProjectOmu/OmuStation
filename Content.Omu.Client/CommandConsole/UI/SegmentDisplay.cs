// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Numerics;
using System.Text;
using Content.Client.Resources;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Omu.Client.CommandConsole.UI;

public sealed class SegmentDisplay : Control
{
    private const float SegmentThickness = 2f;
    private const float SegmentLength = 6f;
    private const float CellGap = 3f;
    private const float ColonWidth = 5f;
    private const float FramePadding = 4f;
    private const float UnlitShade = 0.13f;
    private const string SegmentNames = "abcdefg";
    public const string FontPath = "/Fonts/_Omu/DSEG14/DSEG14Classic-Regular.ttf";
    public const int FontSize = 13;
    private const float PointsPerInch = 72f;
    private const float FontDpi = 96f;
    private const char GhostGlyph = '8';
    private const char AllSegments = '~';
    private const float GlowNear = 0.16f;
    private static readonly TimeSpan FadeTime = TimeSpan.FromSeconds(0.12);
    private static readonly TimeSpan LampTest = TimeSpan.FromSeconds(0.6);
    private static readonly Vector2[] GlowOffsets = [new(1, 0), new(-1, 0), new(0, 1), new(0, -1)];
    private static readonly ProtoId<ShaderPrototype> LetterShader = "SegmentLetters";

    private static readonly Dictionary<char, string> Digits = new()
    {
        ['0'] = "abcdef",
        ['1'] = "bc",
        ['2'] = "abged",
        ['3'] = "abgcd",
        ['4'] = "fgbc",
        ['5'] = "afgcd",
        ['6'] = "afgedc",
        ['7'] = "abc",
        ['8'] = "abcdefg",
        ['9'] = "abcdfg",
        ['-'] = "g",
    };

    [Dependency] private readonly IPrototypeManager _prototype = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    private readonly ShaderInstance _shader;
    private readonly Font _font;
    private string _text = string.Empty;
    private float _digitScale = 1f;
    private int _minDigits;
    private bool _alphanumeric;
    private bool _powered = true;
    private string _previous = string.Empty;
    private TimeSpan _changedAt;
    private TimeSpan _lampTestUntil;

    public SegmentDisplay()
    {
        IoCManager.InjectDependencies(this);

        _shader = _prototype.Index(LetterShader).Instance();
        _font = IoCManager.Resolve<IResourceCache>().GetFont(FontPath, FontSize);
        MouseFilter = MouseFilterMode.Ignore;
        VerticalAlignment = VAlignment.Center;
        HorizontalAlignment = HAlignment.Left;
    }

    public string Text
    {
        get => _text;
        set
        {
            var upper = value.ToUpperInvariant();
            if (_text == upper)
                return;

            _previous = _text;
            _changedAt = _timing.RealTime;
            _text = upper;
            InvalidateMeasure();
        }
    }

    public int MinDigits
    {
        set
        {
            _minDigits = value;
            InvalidateMeasure();
        }
    }

    public bool Alphanumeric
    {
        set
        {
            _alphanumeric = value;
            InvalidateMeasure();
        }
    }

    public Color LitColor { get; set; } = CommandConsoleColors.Phosphor;

    public bool Flashing { get; set; }

    public bool Powered
    {
        set
        {
            if (value && !_powered)
                _lampTestUntil = _timing.RealTime + LampTest;

            _powered = value;
        }
    }

    public float DigitScale
    {
        get => _digitScale;
        set
        {
            _digitScale = value;
            InvalidateMeasure();
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        var metrics = Metrics.For(_digitScale * UIScale);
        var cell = CellWidth(metrics);
        var width = Math.Max(0, _minDigits - Cells(_text)) * (cell + metrics.Gap);
        foreach (var character in _text)
        {
            width += character switch
            {
                ':' => metrics.Colon,
                ',' or '.' => 0f,
                _ => cell + metrics.Gap,
            };
        }

        var size = new Vector2(MathF.Max(0, width - metrics.Gap), metrics.Height) + new Vector2(metrics.Padding * 2);
        return size / UIScale;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        handle.DrawRect(PixelSizeBox, CommandConsoleColors.ScreenBack);

        var metrics = Metrics.For(_digitScale * UIScale);
        var now = _timing.RealTime;
        var testing = _powered && now < _lampTestUntil;
        var dark = !_powered || Flashing && !ConsoleLamp.BlinkLit;
        var text = testing ? LampTestText() : _text;
        var fade = dark || testing ? 0f : Math.Clamp(1f - (float) ((now - _changedAt) / FadeTime), 0f, 1f);
        var previous = fade > 0f && _previous.Length == text.Length ? _previous : null;

        if (_alphanumeric)
            DrawLetters(handle, metrics, text, previous, fade, dark);
        else
            DrawDigits(handle, metrics, text, previous, fade, dark);

        handle.DrawRect(PixelSizeBox, CommandConsoleColors.Bezel, false);
    }

    private void DrawDigits(DrawingHandleScreen handle,
        Metrics metrics,
        string text,
        string? previous,
        float fade,
        bool dark)
    {
        var thickness = metrics.Thickness;
        var dotInset = MathF.Floor((metrics.Length - thickness) / 2f);
        var dot = new Vector2(thickness);
        var x = metrics.Padding;
        var top = metrics.Padding;

        for (var blank = Cells(text); blank < _minDigits; blank++)
        {
            DrawDigit(handle, new Vector2(x, top), string.Empty, string.Empty, fade, metrics);
            x += metrics.Width + metrics.Gap;
        }

        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (character == ':')
            {
                var dotX = x - metrics.Gap + MathF.Floor((metrics.Gap + metrics.Colon - thickness) / 2f);
                var upper = UIBox2.FromDimensions(new Vector2(dotX, top + thickness + dotInset), dot);
                var lowerY = top + thickness * 2 + metrics.Length + dotInset;
                var lower = UIBox2.FromDimensions(new Vector2(dotX, lowerY), dot);
                DrawSegment(handle, upper, !dark);
                DrawSegment(handle, lower, !dark);
                x += metrics.Colon;
                continue;
            }

            if (character is ',' or '.')
            {
                var dotX = x - metrics.Gap + MathF.Floor((metrics.Gap - thickness) / 2f);
                var bottom = top + (thickness + metrics.Length) * 2;
                DrawSegment(handle, UIBox2.FromDimensions(new Vector2(dotX, bottom), dot), !dark);
                continue;
            }

            var lit = dark ? string.Empty : Digits.GetValueOrDefault(character, string.Empty);
            var fading = previous == null ? string.Empty : Digits.GetValueOrDefault(previous[index], string.Empty);
            DrawDigit(handle, new Vector2(x, top), lit, fading, fade, metrics);
            x += metrics.Width + metrics.Gap;
        }
    }

    private void DrawLetters(DrawingHandleScreen handle,
        Metrics metrics,
        string text,
        string? previous,
        float fade,
        bool dark)
    {
        var scale = FontScale(metrics.Height);
        var ghost = Glyph(GhostGlyph, metrics);
        var x = metrics.Padding;
        var top = metrics.Padding + MathF.Floor((metrics.Height - ghost.Size.Y) / 2f);
        var glowOffset = MathF.Max(1f, MathF.Round(UIScale));

        handle.UseShader(_shader);
        for (var blank = Cells(text); blank < _minDigits; blank++)
        {
            handle.DrawString(_font, new Vector2(x, top) + ghost.Offset, GhostGlyph.ToString(), scale, Unlit());
            x += ghost.Size.X + metrics.Gap;
        }

        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (character is ',' or '.')
            {
                if (!dark)
                {
                    var dotX = MathF.Round(x - metrics.Gap / 2f);
                    handle.DrawString(_font, new Vector2(dotX, top + ghost.Offset.Y), ".", scale, LitColor);
                }

                continue;
            }

            if (character == ':')
            {
                var colon = Glyph(character, metrics);
                var colonX = x - metrics.Gap + MathF.Floor((metrics.Gap + metrics.Colon - colon.Size.X) / 2f)
                    + colon.Offset.X;
                if (!dark)
                    handle.DrawString(_font, new Vector2(colonX, top + ghost.Offset.Y), ":", scale, LitColor);

                x += metrics.Colon;
                continue;
            }

            var at = new Vector2(x, top) + ghost.Offset;
            handle.DrawString(_font, at, GhostGlyph.ToString(), scale, Unlit());

            if (previous != null && previous[index] != character && previous[index] != ' ')
                handle.DrawString(_font, at, previous[index].ToString(), scale, LitColor.WithAlpha(fade));

            if (character != ' ' && !dark)
            {
                var glyph = character.ToString();
                foreach (var offset in GlowOffsets)
                {
                    handle.DrawString(_font, at + offset * glowOffset, glyph, scale, LitColor.WithAlpha(GlowNear));
                }

                handle.DrawString(_font, at, glyph, scale, LitColor);
            }

            x += ghost.Size.X + metrics.Gap;
        }

        handle.UseShader(null);
    }

    private void DrawDigit(DrawingHandleScreen handle,
        Vector2 origin,
        string lit,
        string fading,
        float fade,
        Metrics metrics)
    {
        foreach (var name in SegmentNames)
        {
            var box = Segment(name, metrics).Translated(origin);
            handle.DrawRect(box, Unlit());
            if (fade > 0f && fading.Contains(name) && !lit.Contains(name))
                handle.DrawRect(box, LitColor.WithAlpha(fade));
        }

        foreach (var name in lit)
        {
            DrawGlow(handle, Segment(name, metrics).Translated(origin));
        }

        foreach (var name in lit)
        {
            handle.DrawRect(Segment(name, metrics).Translated(origin), LitColor);
        }
    }

    private void DrawSegment(DrawingHandleScreen handle, UIBox2 box, bool lit)
    {
        if (lit)
            DrawGlow(handle, box);

        handle.DrawRect(box, lit ? LitColor : Unlit());
    }

    private void DrawGlow(DrawingHandleScreen handle, UIBox2 box)
    {
        var step = MathF.Max(1f, MathF.Round(UIScale));
        foreach (var offset in GlowOffsets)
        {
            handle.DrawRect(box.Translated(offset * step), LitColor.WithAlpha(GlowNear));
        }
    }

    private string LampTestText()
    {
        var all = _alphanumeric ? AllSegments : GhostGlyph;
        var builder = new StringBuilder(new string(all, Math.Max(0, _minDigits - Cells(_text))));
        foreach (var character in _text)
        {
            builder.Append(character is ':' or '.' or ',' ? character : all);
        }

        return builder.ToString();
    }

    private Color Unlit()
    {
        return new Color(LitColor.R * UnlitShade, LitColor.G * UnlitShade, LitColor.B * UnlitShade);
    }

    private static UIBox2 Segment(char name, Metrics metrics)
    {
        var thickness = metrics.Thickness;
        var length = metrics.Length;
        return name switch
        {
            'a' => UIBox2.FromDimensions(thickness, 0, length, thickness),
            'b' => UIBox2.FromDimensions(thickness + length, thickness, thickness, length),
            'c' => UIBox2.FromDimensions(thickness + length, thickness * 2 + length, thickness, length),
            'd' => UIBox2.FromDimensions(thickness, (thickness + length) * 2, length, thickness),
            'e' => UIBox2.FromDimensions(0, thickness * 2 + length, thickness, length),
            'f' => UIBox2.FromDimensions(0, thickness, thickness, length),
            _ => UIBox2.FromDimensions(thickness, thickness + length, length, thickness),
        };
    }

    public static float FontScale(float height)
    {
        return (MathF.Ceiling(height * PointsPerInch / FontSize) + 0.5f) / FontDpi;
    }

    private float CellWidth(Metrics metrics)
    {
        return _alphanumeric ? Glyph(GhostGlyph, metrics).Size.X : metrics.Width;
    }

    private GlyphInk Glyph(char character, Metrics metrics)
    {
        var scale = FontScale(metrics.Height);
        if (!_font.TryGetCharMetrics(new Rune(character), scale, out var glyph))
            return default;

        var offset = new Vector2(-glyph.BearingX, glyph.BearingY - _font.GetAscent(scale));
        return new GlyphInk(offset, new Vector2(glyph.Width, glyph.Height));
    }

    private static int Cells(string text)
    {
        var cells = 0;
        foreach (var character in text)
        {
            if (character is not (':' or ',' or '.'))
                cells++;
        }

        return cells;
    }

    private readonly record struct GlyphInk(Vector2 Offset, Vector2 Size);

    private readonly record struct Metrics(float Thickness, float Length, float Gap, float Colon, float Padding)
    {
        public float Width => Thickness * 2 + Length;
        public float Height => Thickness * 3 + Length * 2;

        public static Metrics For(float unit)
        {
            return new Metrics(Snap(SegmentThickness * unit),
                Snap(SegmentLength * unit),
                Snap(CellGap * unit),
                Snap(ColonWidth * unit),
                Snap(FramePadding * unit));
        }

        private static float Snap(float pixels)
        {
            return MathF.Max(1f, MathF.Floor(pixels + 0.5f));
        }
    }
}
