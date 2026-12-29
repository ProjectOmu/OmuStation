// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Timing;

namespace Content.Omu.Client.CommandConsole.UI;

public sealed class ConsoleLamp : Control
{
    private const float BlinkSeconds = 0.5f;
    private const float LampSize = 13f;
    private const int GlowRings = 6;
    private const float GlowReach = 1.6f;
    private const float GlowStrength = 0.09f;
    private const float CoreShare = 0.5f;
    private const float CoreWhiteness = 0.45f;
    private static readonly Color Off = Color.FromHex("#1C1C21");
    private static readonly Color Rim = Color.FromHex("#111114");

    private Color? _color;
    private bool _blink;

    public ConsoleLamp()
    {
        MinSize = new Vector2(LampSize, LampSize);
        VerticalAlignment = VAlignment.Center;
        HorizontalAlignment = HAlignment.Center;
        MouseFilter = MouseFilterMode.Ignore;
    }

    public float Diameter
    {
        set => MinSize = new Vector2(value, value);
    }

    public bool Powered { get; set; } = true;

    public Color LitColor
    {
        set => _color = value;
    }

    public static bool BlinkLit =>
        IoCManager.Resolve<IGameTiming>().RealTime.TotalSeconds % (BlinkSeconds * 2) < BlinkSeconds;

    public void Set(Color? color, bool blink = false)
    {
        _color = color;
        _blink = blink;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var center = PixelSize / 2f;
        var radius = MathF.Min(PixelSize.X, PixelSize.Y) / 2f;
        var lit = Powered && _color is { } color && (!_blink || BlinkLit) ? color : (Color?) null;

        var socket = UIScale * MathF.Max(1f, radius / (LampSize / 2f * UIScale));
        var light = radius - 3f * socket;
        handle.DrawCircle(center, radius, Color.ToSrgb(CommandConsoleColors.Bezel));
        handle.DrawCircle(center, radius - socket, Color.ToSrgb(Rim));

        if (lit is { } glow)
        {
            for (var ring = GlowRings; ring >= 1; ring--)
            {
                var share = ring / (float) GlowRings;
                var reach = radius + (radius * GlowReach - radius) * share;
                handle.DrawCircle(center, reach, Color.ToSrgb(glow.WithAlpha(GlowStrength * (1f - share * 0.6f))));
            }
        }

        handle.DrawCircle(center, light, Color.ToSrgb(lit ?? Off));
        if (lit is { } hot)
        {
            var core = Color.InterpolateBetween(hot, Color.White, CoreWhiteness);
            handle.DrawCircle(center, light * CoreShare, Color.ToSrgb(core));
        }

        var shine = Color.White.WithAlpha(lit != null ? 0.55f : 0.12f);
        handle.DrawCircle(center - new Vector2(light * 0.35f), light * 0.45f, Color.ToSrgb(shine));
    }
}
