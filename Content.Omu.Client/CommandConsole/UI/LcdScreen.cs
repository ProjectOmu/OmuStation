// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Graphics;
using Robust.Shared.Input;
using Robust.Shared.Timing;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Omu.Client.CommandConsole.UI;

public sealed class LcdScreen : Control
{
    public const int DotsWide = 160;
    public const int DotsHigh = 200;
    public const int LineHeight = 9;

    private const int DotSize = 2;
    private const float Smear = 23f;
    private const float OffInk = 0.06f;
    private const float GridShade = 0.78f;
    private const float Settled = 0.002f;
    private static readonly TimeSpan FlashTime = TimeSpan.FromSeconds(0.12);
    private static readonly TimeSpan RefreshStep = TimeSpan.FromSeconds(0.08);

    private static readonly (Rgba32 Back, Rgba32 Ink) Reflective = (new Rgba32(163, 176, 138), new Rgba32(26, 36, 24));
    private static readonly (Rgba32 Back, Rgba32 Ink) Backlit = (new Rgba32(132, 214, 170), new Rgba32(14, 40, 28));

    [Dependency] private readonly IClyde _clyde = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    private readonly bool[] _dots = new bool[DotsWide * DotsHigh];
    private readonly float[] _shown = new float[DotsWide * DotsHigh];
    private readonly List<(UIBox2i Box, Action Press, bool PassThrough)> _hits = new();
    private UIBox2i? _flash;
    private TimeSpan _flashUntil;
    private OwnedTexture? _texture;
    private Rgba32[] _pixels = [];
    private int _cell;
    private bool _dirty = true;
    private bool _litShown;
    private TimeSpan _lastDraw;
    private TimeSpan _refreshAt = TimeSpan.MinValue;

    public LcdScreen()
    {
        IoCManager.InjectDependencies(this);
        MinSize = new Vector2(DotsWide * DotSize, DotsHigh * DotSize);
        MouseFilter = MouseFilterMode.Stop;
    }

    public bool Backlight { get; set; }

    public static int TextWidth(string text, int scale = 1)
    {
        return text.Length == 0 ? 0 : text.Length * LcdFont.Advance * scale - scale;
    }

    public void Refresh()
    {
        _refreshAt = _timing.RealTime;
    }

    public void Clear()
    {
        Array.Clear(_dots);
        _hits.Clear();
    }

    public void Dot(int x, int y, bool on = true)
    {
        if (x < 0 || y < 0 || x >= DotsWide || y >= DotsHigh)
            return;

        _dots[y * DotsWide + x] = on;
    }

    public void Fill(int x, int y, int width, int height, bool on = true)
    {
        for (var row = y; row < y + height; row++)
        {
            for (var column = x; column < x + width; column++)
            {
                Dot(column, row, on);
            }
        }
    }

    public void HLine(int x, int y, int width, bool on = true, bool dotted = false)
    {
        for (var column = x; column < x + width; column++)
        {
            if (!dotted || column % 2 == 0)
                Dot(column, y, on);
        }
    }

    public void VLine(int x, int y, int height, bool on = true, bool dotted = false)
    {
        for (var row = y; row < y + height; row++)
        {
            if (!dotted || row % 2 == 0)
                Dot(x, row, on);
        }
    }

    public void Frame(int x, int y, int width, int height, bool on = true, bool dotted = false)
    {
        HLine(x + 1, y, width - 2, on, dotted);
        HLine(x + 1, y + height - 1, width - 2, on, dotted);
        VLine(x, y + 1, height - 2, on, dotted);
        VLine(x + width - 1, y + 1, height - 2, on, dotted);
    }

    public void Text(int x, int y, string text, bool on = true, int scale = 1)
    {
        foreach (var character in text)
        {
            var glyph = LcdFont.Glyph(character);
            if (glyph >= 0)
            {
                for (var row = 0; row < LcdFont.GlyphHeight; row++)
                {
                    for (var column = 0; column < LcdFont.GlyphWidth; column++)
                    {
                        if (LcdFont.GlyphDot(glyph, column, row))
                            Fill(x + column * scale, y + row * scale, scale, scale, on);
                    }
                }
            }

            x += LcdFont.Advance * scale;
        }
    }

    public void Center(int y, string text, bool on = true, int scale = 1)
    {
        Text((DotsWide - TextWidth(text, scale)) / 2, y, text, on, scale);
    }

    public void Right(int right, int y, string text, bool on = true)
    {
        Text(right - TextWidth(text), y, text, on);
    }

    public void Icon(int x, int y, LcdIcon icon)
    {
        for (var row = 0; row < LcdFont.IconSize; row++)
        {
            for (var column = 0; column < LcdFont.IconSize; column++)
            {
                if (LcdFont.IconDot(icon, column, row))
                    Fill(x + column * 2, y + row * 2, 2, 2);
            }
        }
    }

    public void Hit(int x, int y, int width, int height, Action press, bool passThrough = false)
    {
        _hits.Add((new UIBox2i(x, y, x + width, y + height), press, passThrough));
    }

    public bool Flashing(int x, int y)
    {
        return _flash is { } flash && flash.Left == x && flash.Top == y && _timing.RealTime < _flashUntil;
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);

        if (args.Function != EngineKeyFunctions.UIClick || PixelSize.X <= 0 || PixelSize.Y <= 0)
            return;

        var x = (int) (args.RelativePixelPosition.X / PixelSize.X * DotsWide);
        var y = (int) (args.RelativePixelPosition.Y / PixelSize.Y * DotsHigh);
        for (var index = _hits.Count - 1; index >= 0; index--)
        {
            var (box, press, passThrough) = _hits[index];
            if (!box.Contains(new Vector2i(x, y), false))
                continue;

            if (passThrough)
            {
                press();
                continue;
            }

            _flash = box;
            _flashUntil = _timing.RealTime + FlashTime;
            CommandConsoleSounds.Play(CommandConsoleSounds.Key);
            press();
            args.Handle();
            return;
        }
    }

    // UI code. woe upon ye who enter here. e-ink display. ever had a kindle or a nook? this makes the handheld console
    // display behave that way.
    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var now = _timing.RealTime;
        var step = 1f - MathF.Exp(-Smear * (float) Math.Min((now - _lastDraw).TotalSeconds, 0.25));
        _lastDraw = now;

        var cell = Math.Max(DotSize, (int) MathF.Round(DotSize * UIScale));
        if (_texture == null || cell != _cell)
        {
            _cell = cell;
            _texture?.Dispose();
            _pixels = new Rgba32[DotsWide * cell * DotsHigh * cell];
            _texture = _clyde.CreateBlankTexture<Rgba32>(new Vector2i(DotsWide * cell, DotsHigh * cell),
                nameof(LcdScreen),
                new TextureLoadParameters { SampleParameters = new TextureSampleParameters { Filter = false } });
            _dirty = true;
        }

        var refresh = now - _refreshAt;
        if (refresh < RefreshStep * 2)
        {
            Array.Fill(_shown, refresh < RefreshStep ? 1f : 0f);
            Paint();
            _texture.SetSubImage(Vector2i.Zero, _texture.Size, new ReadOnlySpan<Rgba32>(_pixels));
            handle.DrawTextureRect(_texture, PixelSizeBox);
            return;
        }

        var moving = false;
        for (var index = 0; index < _dots.Length; index++)
        {
            var target = _dots[index] ? 1f : 0f;
            var gap = target - _shown[index];
            if (MathF.Abs(gap) < Settled)
            {
                if (_shown[index] != target)
                {
                    _shown[index] = target;
                    moving = true;
                }

                continue;
            }

            _shown[index] += gap * step;
            moving = true;
        }

        if (moving || _dirty || Backlight != _litShown)
        {
            Paint();
            _texture.SetSubImage(Vector2i.Zero, _texture.Size, new ReadOnlySpan<Rgba32>(_pixels));
            _dirty = false;
            _litShown = Backlight;
        }

        handle.DrawTextureRect(_texture, PixelSizeBox);
    }

    private void Paint()
    {
        var (back, ink) = Backlight ? Backlit : Reflective;
        var stride = DotsWide * _cell;
        for (var y = 0; y < DotsHigh; y++)
        {
            for (var x = 0; x < DotsWide; x++)
            {
                var amount = OffInk + (1f - OffInk) * _shown[y * DotsWide + x];
                var face = Mix(back, ink, amount);
                var grid = Mix(back, face, GridShade);
                for (var row = 0; row < _cell; row++)
                {
                    var start = (y * _cell + row) * stride + x * _cell;
                    for (var column = 0; column < _cell; column++)
                    {
                        _pixels[start + column] = row == _cell - 1 || column == _cell - 1 ? grid : face;
                    }
                }
            }
        }
    }

    private static Rgba32 Mix(Rgba32 from, Rgba32 to, float amount)
    {
        return new Rgba32(
            (byte) (from.R + (to.R - from.R) * amount),
            (byte) (from.G + (to.G - from.G) * amount),
            (byte) (from.B + (to.B - from.B) * amount));
    }

    protected override void ExitedTree()
    {
        base.ExitedTree();

        _texture?.Dispose();
        _texture = null;
    }
}
