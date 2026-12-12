// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface.Controls;

namespace Content.Omu.Client.CommandConsole.UI;

public sealed class SquareKey : BaseButton
{
    private static readonly Color Fill = Color.FromHex("#303246");
    private static readonly Color Hover = Color.FromHex("#3A3D55");
    private static readonly Color Edge = Color.FromHex("#1A1B27");

    public SquareKey()
    {
        MuteSounds = true;
        VerticalAlignment = VAlignment.Center;
        OnButtonDown += _ => CommandConsoleSounds.Play(CommandConsoleSounds.KeyPress.Down);
        OnButtonUp += _ => CommandConsoleSounds.Play(CommandConsoleSounds.KeyPress.Up);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var pressed = DrawMode == DrawModeEnum.Pressed;
        var fill = DrawMode == DrawModeEnum.Hover ? Hover : Fill;

        var unit = UIScale;
        var width = PixelSize.X;
        var top = pressed ? ConsoleKey.PressDepth * unit : 0;
        var bottom = PixelSize.Y - (pressed ? ConsoleKey.PressedLip : ConsoleKey.Lip) * unit;
        var shade = top + (bottom - top) * ConsoleKey.ShadeHeight;

        handle.DrawRect(new UIBox2(0, top, width, PixelSize.Y), Color.ToSrgb(Edge));
        handle.DrawRect(new UIBox2(0, top, width, bottom), Color.ToSrgb(fill));
        handle.DrawRect(new UIBox2(0, top, width, shade), Color.ToSrgb(ConsoleKey.Highlight));
        handle.DrawLine(new Vector2(0, top), new Vector2(width, top), ConsoleKey.TopEdge);
    }
}
