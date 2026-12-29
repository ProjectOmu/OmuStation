// SPDX-License-Identifier: MIT

using System.Numerics;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using DrawDepth = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Omu.Client.Billiards;

public readonly record struct BilliardsItemSprite(
    EntityUid Item,
    MapId Map,
    Vector2 Position,
    Angle? Rotation,
    Angle Heading,
    float Scale);

public sealed class BilliardsItemOverlay : Overlay
{
    [Dependency] private readonly IEntityManager _entity = default!;

    private readonly SpriteSystem _sprite;

    public readonly List<BilliardsItemSprite> Sprites = [];

    public BilliardsItemOverlay()
    {
        IoCManager.InjectDependencies(this);

        _sprite = _entity.System<SpriteSystem>();
        ZIndex = (int) DrawDepth.SmallObjects;
    }

    public override OverlaySpace Space => OverlaySpace.WorldSpaceEntities;

    protected override void Draw(in OverlayDrawArgs args)
    {
        var eye = args.Viewport.Eye?.Rotation ?? Angle.Zero;
        foreach (var item in Sprites)
        {
            if (item.Map != args.MapId || !_entity.TryGetComponent(item.Item, out SpriteComponent? sprite))
                continue;

            var local = sprite.LocalMatrix;
            sprite.LocalMatrix = Matrix3x2.CreateScale(item.Scale) * local;
            try
            {
                _sprite.RenderSprite((item.Item, sprite),
                    args.WorldHandle,
                    eye,
                    item.Rotation ?? -eye,
                    item.Position,
                    (item.Heading + eye).GetDir());
            }
            finally
            {
                sprite.LocalMatrix = local;
            }
        }

        args.WorldHandle.SetTransform(Matrix3x2.Identity);
    }
}
