// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Numerics;
using Robust.Client.Graphics;

namespace Content.Omu.Client.CommandConsole.UI;

public sealed class HandheldShellStyleBox : StyleBox
{
    private const float Chamfer = 14f;
    private const float ScrewOffset = 10f;


    public Color Tint { get; set; } = Color.FromHex("#41579A");

    protected override void DoDraw(DrawingHandleScreen handle, UIBox2 box, float uiScale)
    {
        var cut = Chamfer * uiScale;
        var bottom = CommandConsoleColors.Scaled(Tint, 0.62f);

        Shape(handle, box, cut, Color.FromHex("#0A0A0D"));
        var inner = new UIBox2(box.Left + uiScale, box.Top + uiScale, box.Right - uiScale, box.Bottom - uiScale);
        Shape(handle, inner, cut - uiScale * 0.4f, bottom);
        var body = new UIBox2(inner.Left, inner.Top, inner.Right, inner.Bottom - 3 * uiScale);
        Shape(handle, body, cut - uiScale * 0.4f, Tint);

        handle.DrawLine(new Vector2(inner.Left + cut, inner.Top + uiScale),
            new Vector2(inner.Right - cut, inner.Top + uiScale),
            Color.ToSrgb(Color.White.WithAlpha(0.18f)));

        var screws = new UIBox2(box.Left + ScrewOffset * uiScale,
            box.Top + ScrewOffset * uiScale,
            box.Right - ScrewOffset * uiScale,
            box.Bottom - ScrewOffset * uiScale);
        ScrewPlateStyleBox.DrawCornerScrews(handle, screws, uiScale);
    }

    private void Shape(DrawingHandleScreen handle, UIBox2 box, float cut, Color color)
    {
        Polygon(handle, color,
            new Vector2(box.Left + cut, box.Top),
            new Vector2(box.Right - cut, box.Top),
            new Vector2(box.Right, box.Top + cut),
            new Vector2(box.Right, box.Bottom - cut),
            new Vector2(box.Right - cut, box.Bottom),
            new Vector2(box.Left + cut, box.Bottom),
            new Vector2(box.Left, box.Bottom - cut),
            new Vector2(box.Left, box.Top + cut));
    }

    private void Polygon(DrawingHandleScreen handle, Color color, params Vector2[] corners)
    {
        handle.DrawPrimitives(DrawPrimitiveTopology.TriangleFan, corners, Color.ToSrgb(color));
    }
}
