// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Numerics;
using Content.Client.Resources;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Timing;

namespace Content.Omu.Client.CommandConsole.UI;

public sealed class SplitFlapDisplay : Control
{
    private const string SheetPath = "/Textures/_Omu/Interface/CommandConsole/flap_glyphs.png";
    private const string Characters = " ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789:-";
    private const int CellWidth = 14;
    private const int CellHeight = 23;
    private const int Hinge = 11;
    private const int CellGap = 1;
    private const float SpriteScale = 2f;
    private const float FlipSeconds = 0.06f;
    private static readonly TimeSpan ClatterLength = TimeSpan.FromSeconds(0.5);
    private static readonly Color FoldShade = Color.FromHex("#8A8A8A");

    private static int _nextClatter;
    private static TimeSpan _clatterUntil;

    [Dependency] private readonly IGameTiming _timing = default!;

    private readonly Texture _sheet;
    private int[] _shown = [];
    private int[] _target = [];
    private float[] _progress = [];
    private string _text = string.Empty;

    public SplitFlapDisplay()
    {
        IoCManager.InjectDependencies(this);

        _sheet = IoCManager.Resolve<IResourceCache>().GetTexture(SheetPath);
        MouseFilter = MouseFilterMode.Ignore;
    }

    public int Length
    {
        get => _shown.Length;
        set
        {
            _shown = new int[value];
            _target = new int[value];
            _progress = new float[value];
            MinSize = new Vector2(value * (CellWidth + CellGap) - CellGap, CellHeight) * SpriteScale;
            Text = _text;
        }
    }

    public bool Centered { get; set; }

    public string Text
    {
        get => _text;
        set
        {
            _text = value.ToUpperInvariant();
            var length = _target.Length;
            var padded = Centered
                ? _text.PadLeft((length + _text.Length) / 2).PadRight(length)
                : _text.PadRight(length);

            for (var index = 0; index < length; index++)
            {
                var found = Characters.IndexOf(padded[index]);
                _target[index] = found < 0 ? 0 : found;
            }
        }
    }

    // UI code. woe upon ye who enter here. each flap only goes forward one letter at a time until it hits the target,
    // so changes roll through the alphabet, like a real split-flap board. TAKTAKTAKTAKTAKTAKTAKTAKTAK
    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        var turning = false;
        for (var index = 0; index < _shown.Length; index++)
        {
            if (_progress[index] > 0f)
            {
                _progress[index] += args.DeltaSeconds / FlipSeconds;
                if (_progress[index] >= 1f)
                {
                    _shown[index] = (_shown[index] + 1) % Characters.Length;
                    _progress[index] = 0f;
                }

                turning = true;
            }
            else if (_shown[index] != _target[index])
            {
                _progress[index] = 0.001f;
                turning = true;
            }
        }

        if (!turning || _timing.RealTime < _clatterUntil)
            return;

        var clatter = CommandConsoleSounds.FlapClatter;
        CommandConsoleSounds.Play(clatter[_nextClatter]);
        _nextClatter = (_nextClatter + 1) % clatter.Length;
        _clatterUntil = _timing.RealTime + ClatterLength;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var unit = SpriteScale * UIScale;
        for (var index = 0; index < _shown.Length; index++)
        {
            var origin = new Vector2(index * (CellWidth + CellGap) * unit, 0);
            var shown = _shown[index];
            var progress = _progress[index];
            if (progress <= 0f)
            {
                DrawPart(handle, shown, origin, 0, 0, CellWidth, CellHeight, unit);
                continue;
            }

            var next = (shown + 1) % Characters.Length;
            DrawPart(handle, next, origin, 0, 0, CellWidth, CellHeight, unit);
            DrawPart(handle, shown, origin, 1, Hinge + 1, CellWidth - 2, CellHeight - Hinge - 2, unit);

            if (progress < 0.5f)
            {
                var height = (Hinge - 1) * (1f - progress * 2f);
                var top = new UIBox2(origin.X + unit, origin.Y + (Hinge - height) * unit,
                    origin.X + (CellWidth - 1) * unit, origin.Y + Hinge * unit);
                handle.DrawTextureRectRegion(_sheet, top, Region(shown, 1, 1, CellWidth - 2, Hinge - 1), FoldShade);
            }
            else
            {
                var height = (CellHeight - Hinge - 2) * (progress - 0.5f) * 2f;
                var bottom = new UIBox2(origin.X + unit, origin.Y + (Hinge + 1) * unit,
                    origin.X + (CellWidth - 1) * unit, origin.Y + (Hinge + 1 + height) * unit);
                handle.DrawTextureRectRegion(_sheet, bottom,
                    Region(next, 1, Hinge + 1, CellWidth - 2, CellHeight - Hinge - 2), FoldShade);
            }
        }
    }

    private void DrawPart(DrawingHandleScreen handle,
        int glyph,
        Vector2 origin,
        int x,
        int y,
        int width,
        int height,
        float unit)
    {
        var box = UIBox2.FromDimensions(origin + new Vector2(x, y) * unit, new Vector2(width, height) * unit);
        handle.DrawTextureRectRegion(_sheet, box, Region(glyph, x, y, width, height));
    }

    private static UIBox2 Region(int glyph, int x, int y, int width, int height)
    {
        return UIBox2.FromDimensions(glyph * CellWidth + x, y, width, height);
    }
}
