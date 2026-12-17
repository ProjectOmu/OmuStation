// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Numerics;
using Content.Client.Resources;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Input;

namespace Content.Omu.Client.CommandConsole.UI;

public sealed class Thumbwheel : Control
{
    private const string SheetPath = "/Textures/_Omu/Interface/CommandConsole/thumbwheel.png";
    private const int FrameWidth = 22;
    private const int FrameHeight = 56;
    private const int Frames = 4;
    private const float SpriteScale = 2f;
    private const float DragStep = 14f;

    private readonly Texture _sheet;
    private int _frame;
    private float? _dragFrom;

    public event Action<int>? OnRolled;

    public Thumbwheel()
    {
        _sheet = IoCManager.Resolve<IResourceCache>().GetTexture(SheetPath);
        MinSize = new Vector2(FrameWidth, FrameHeight) * SpriteScale;
        MouseFilter = MouseFilterMode.Stop;
        VerticalAlignment = VAlignment.Center;
    }

    public bool Disabled { get; set; }

    protected override void MouseWheel(GUIMouseWheelEventArgs args)
    {
        base.MouseWheel(args);

        if (args.Delta.Y == 0)
            return;

        Roll(args.Delta.Y > 0 ? -1 : 1);
        args.Handle();
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);

        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        _dragFrom = args.RelativePixelPosition.Y;
        args.Handle();
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);

        if (args.Function == EngineKeyFunctions.UIClick)
            _dragFrom = null;
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);

        if (_dragFrom is not { } from)
            return;

        var moved = args.RelativePixelPosition.Y - from;
        if (MathF.Abs(moved) < DragStep * UIScale)
            return;

        _dragFrom = args.RelativePixelPosition.Y;
        Roll(moved > 0 ? 1 : -1);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var region = UIBox2.FromDimensions(_frame * FrameWidth, 0, FrameWidth, FrameHeight);
        handle.DrawTextureRectRegion(_sheet, PixelSizeBox, region);
        ScrewPlateStyleBox.DrawCornerScrews(handle, PixelSizeBox, UIScale);
    }

    private void Roll(int direction)
    {
        if (Disabled)
        {
            CommandConsoleSounds.PlayRefusal(CommandConsoleSounds.Deny);
            return;
        }

        _frame = (_frame + direction + Frames) % Frames;
        CommandConsoleSounds.Play(CommandConsoleSounds.Dial);
        OnRolled?.Invoke(direction);
    }
}
