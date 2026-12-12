// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Numerics;
using Robust.Client.Graphics;

namespace Content.Omu.Client.CommandConsole.UI;

public sealed class ScrewPlateStyleBox : StyleBox
{
    private const float ScrewInset = 7f;
    private const float HeadRadius = 1.4f;
    private const float RimRadius = 2f;
    private const float ShadowRadius = 2.6f;

    private static readonly Color Head = Color.FromHex("#6E6E78");
    private static readonly Color Rim = Color.FromHex("#1C1C21");

    public Color Fill { get; init; }
    public Color Edge { get; init; }
    public float EdgeThickness { get; init; }

    protected override void DoDraw(DrawingHandleScreen handle, UIBox2 box, float uiScale)
    {
        var edge = EdgeThickness * uiScale;
        handle.DrawRect(box, Edge);
        handle.DrawRect(new UIBox2(box.Left + edge, box.Top + edge, box.Right - edge, box.Bottom - edge), Fill);

        DrawCornerScrews(handle, box, uiScale);
    }

    public static void DrawCornerScrews(DrawingHandleScreen handle, UIBox2 box, float uiScale)
    {
        var inset = MathF.Round(ScrewInset * uiScale);
        var left = box.Left + inset;
        var right = box.Right - inset;
        var top = box.Top + inset;
        var bottom = box.Bottom - inset;
        DrawScrew(handle, new Vector2(left, top), uiScale);
        DrawScrew(handle, new Vector2(right, top), uiScale);
        DrawScrew(handle, new Vector2(left, bottom), uiScale);
        DrawScrew(handle, new Vector2(right, bottom), uiScale);
    }

    public static void DrawScrew(DrawingHandleScreen handle, Vector2 screw, float uiScale)
    {
        handle.DrawCircle(screw, ShadowRadius * uiScale, Color.ToSrgb(Rim.WithAlpha(0.45f)));
        handle.DrawCircle(screw, RimRadius * uiScale, Color.ToSrgb(Rim));
        handle.DrawCircle(screw, HeadRadius * uiScale, Color.ToSrgb(Head));
    }
}
