// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Numerics;
using Content.Client.Resources;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.Timing;

namespace Content.Omu.Client.CommandConsole.UI;

public sealed class GuardSwitch : Control
{
    private const float OpenCoverHeight = 0.2f;
    private const float PressSeconds = 0.15f;
    private const string SpritePath = "/Textures/_Omu/Interface/CommandConsole";

    private static readonly Vector2[] ScrewSpots =
    [
        new(2.5f, 2.5f),
        new(21.5f, 2.5f),
        new(2.5f, 27.5f),
        new(21.5f, 27.5f),
    ];

    private readonly IResourceCache _cache;
    private readonly Font _font;
    private bool _open;
    private bool _on;
    private float _pressedLeft;

    public event Action<bool>? OnCover;
    public event Action<bool>? OnFlipped;
    public event Action? OnPushed;

    public GuardSwitch()
    {
        _cache = IoCManager.Resolve<IResourceCache>();
        _font = _cache.GetFont(EngravedLabel.FontPath, 7);
        MinSize = new Vector2(48, 60);
        MouseFilter = MouseFilterMode.Stop;
        VerticalAlignment = VAlignment.Center;
    }

    public bool IsButton { get; set; }

    public bool Disabled { get; set; }

    public bool Locked { get; set; }

    public string CoverText { get; set; } = string.Empty;

    public bool On
    {
        get => _on;
        set
        {
            _on = value;
            if (value)
                _open = true;
        }
    }

    public void Close()
    {
        _open = false;
        _on = false;
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);

        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        args.Handle();

        if (!_open)
        {
            if (Locked)
            {
                CommandConsoleSounds.PlayRefusal(CommandConsoleSounds.Deny);
                return;
            }

            _open = true;
            CommandConsoleSounds.Play(CommandConsoleSounds.Cover);
            OnCover?.Invoke(true);
            return;
        }

        if (args.RelativePixelPosition.Y < PixelSize.Y * OpenCoverHeight)
        {
            if (_on)
                return;

            _open = false;
            CommandConsoleSounds.Play(CommandConsoleSounds.Cover);
            OnCover?.Invoke(false);
            return;
        }

        if (Disabled)
        {
            CommandConsoleSounds.PlayRefusal(CommandConsoleSounds.Deny);
            return;
        }

        if (IsButton)
        {
            _pressedLeft = PressSeconds;
            CommandConsoleSounds.Play(CommandConsoleSounds.Push);
            OnPushed?.Invoke();
            return;
        }

        _on = !_on;
        CommandConsoleSounds.Play(CommandConsoleSounds.Flip);
        OnFlipped?.Invoke(_on);
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        _pressedLeft = MathF.Max(0, _pressedLeft - args.DeltaSeconds);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var state = !_open ? "closed" : IsButton ? _pressedLeft > 0 ? "pressed" : "open" : _on ? "on" : "off";
        var texture = _cache.GetTexture($"{SpritePath}/{(IsButton ? "button" : "switch")}_{state}.png");
        handle.DrawTextureRect(texture, PixelSizeBox);

        var spritePixel = (Vector2) PixelSize / texture.Size;
        foreach (var spot in ScrewSpots)
        {
            ScrewPlateStyleBox.DrawScrew(handle, spot * spritePixel, UIScale);
        }

        if (_open || CoverText.Length == 0)
            return;

        var unit = UIScale;
        var size = handle.GetDimensions(_font, CoverText, unit);
        var position = new Vector2((PixelSize.X - size.X) / 2f, PixelSize.Y - size.Y - 7 * unit);
        handle.DrawString(_font, position + new Vector2(0, unit), CoverText, unit, Color.Black.WithAlpha(0.6f));
        handle.DrawString(_font, position, CoverText, unit, Color.White);
    }
}
