// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Numerics;
using Content.Shared.Holopad;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Shared.Utility;

namespace Content.Omu.Client.CommandConsole.UI;

public sealed class ConsolePortrait : Control
{
    private const float FrameSize = 88f;
    private const float Zoom = 5f;
    private const float HeadLift = 8f;
    private const float HologramFill = 0.9f;

    [Dependency] private readonly IEntityManager _entities = default!;

    private readonly SpriteSystem _sprite;
    private readonly TransformSystem _transform;

    private EntityUid? _subject;
    private Texture? _hologram;
    private Color _hologramColor = Color.White;

    public ConsolePortrait()
    {
        IoCManager.InjectDependencies(this);

        _sprite = _entities.System<SpriteSystem>();
        _transform = _entities.System<TransformSystem>();
        SetSize = new Vector2(FrameSize);
        RectClipContent = true;
        MouseFilter = MouseFilterMode.Ignore;
    }

    public bool Powered { get; set; } = true;

    public void SetEntity(EntityUid? subject)
    {
        _subject = subject;
        _hologram = null;
        if (subject is not { } uid
            || !_entities.TryGetComponent(uid, out HolographicAvatarComponent? avatar)
            || avatar.LayerData is not [{ RsiPath: { } path, State: { } state } layer, ..])
        {
            return;
        }

        _hologram = _sprite.Frame0(new SpriteSpecifier.Rsi(new ResPath(path), state));
        _hologramColor = layer.Color ?? Color.White;
    }

    protected override void Draw(IRenderHandle handle)
    {
        base.Draw(handle);

        if (Powered && _hologram is { } hologram)
        {
            var size = PixelSize.X * HologramFill;
            var box = UIBox2.FromDimensions((PixelSize - new Vector2(size)) / 2f, new Vector2(size));
            handle.DrawingHandleScreen.DrawTextureRect(hologram, box, _hologramColor);
            return;
        }

        if (!Powered
            || _subject is not { } uid
            || !_entities.TryGetComponent(uid, out SpriteComponent? sprite)
            || !_entities.TryGetComponent(uid, out TransformComponent? xform))
        {
            return;
        }

        _sprite.ForceUpdate(uid);

        var scale = Zoom * UIScale;
        var position = PixelSize / 2f + new Vector2(0f, HeadLift * scale);
        handle.DrawEntity(uid,
            position,
            new Vector2(scale),
            Angle.Zero,
            Angle.Zero,
            Direction.South,
            sprite,
            xform,
            _transform);
    }
}
