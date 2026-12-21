// SPDX-License-Identifier: MIT

using System.Numerics;
using Content.Client.Resources;
using Content.Omu.Shared.ArmWrestling;
using Content.Shared.CCVar;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Omu.Client.ArmWrestling;

public sealed class ArmWrestlingOverlay : Overlay
{
    [Dependency] private readonly IConfigurationManager _config = default!;
    [Dependency] private readonly IEntityManager _entity = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IPlayerManager _player = default!;
    [Dependency] private readonly IPrototypeManager _prototype = default!;
    [Dependency] private readonly IResourceCache _resource = default!;
    [Dependency] private readonly IUserInterfaceManager _ui = default!;

    private const string LargeSheet = "/Textures/_Omu/Interface/ArmWrestling/keys.png";
    private const string SmallSheet = "/Textures/_Omu/Interface/ArmWrestling/keys_small.png";
    private const int SheetColumns = 4;
    private const float ScreenScale = 2f;
    private const float HeadMargin = 0.2f;
    private const float ShakePixels = 3f;
    private const float ShakeRate = 40f;

    private static readonly TimeSpan FumbleFlash = TimeSpan.FromSeconds(0.35);
    private static readonly ProtoId<ShaderPrototype> Unshaded = "unshaded";

    private readonly SharedTransformSystem _transform;
    private readonly SpriteSystem _sprite;
    private readonly ShaderInstance _shader;
    private readonly KeySheet _large;
    private readonly KeySheet _small;
    private readonly Dictionary<EntityUid, (int Fumbles, TimeSpan? Time)> _fumbles = [];

    public ArmWrestlingOverlay()
    {
        IoCManager.InjectDependencies(this);

        _transform = _entity.System<SharedTransformSystem>();
        _sprite = _entity.System<SpriteSystem>();
        _shader = _prototype.Index(Unshaded).Instance();
        _large = new KeySheet(_resource.GetTexture(LargeSheet), 24, 27, 2);
        _small = new KeySheet(_resource.GetTexture(SmallSheet), 7, 11, 1);
    }

    public override OverlaySpace Space => OverlaySpace.WorldSpaceBelowFOV | OverlaySpace.ScreenSpace;

    public void Forget(EntityUid uid)
    {
        _fumbles.Remove(uid);
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var screen = args.Space == OverlaySpace.ScreenSpace;
        if (screen && args.ViewportControl == null)
            return;

        var uiScale = _config.GetCVar(CVars.DisplayUIScale);
        if (uiScale == 0f)
            uiScale = _ui.DefaultUIScale;

        var keys = screen ? _large : _small;
        var unit = screen
            ? MathF.Max(1f, MathF.Round(ScreenScale * uiScale))
            : 1f / EyeManager.PixelsPerMeter;
        var steady = _config.GetCVar(CCVars.ReducedMotion);
        var local = _player.LocalEntity;
        _entity.TryGetComponent(local, out ArmWrestlerComponent? own);
        var eye = args.Viewport.Eye?.Rotation ?? Angle.Zero;
        var bounds = args.WorldAABB.Enlarged(2f);
        var handle = args.DrawingHandle;
        handle.UseShader(_shader);

        using var query = _entity.AllEntityQueryEnumerator<ArmWrestlerComponent, SpriteComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var wrestler, out var sprite, out var xform))
        {
            var mine = uid == local;
            if (mine != screen
                || xform.MapID != args.MapId
                || (!mine && own?.Table == wrestler.Table)
                || !_entity.TryGetComponent(wrestler.Table, out ArmWrestlingTableComponent? table)
                || table.RoundStart is not { } start
                || _timing.CurTime < start)
            {
                continue;
            }

            var world = _transform.GetWorldPosition(xform);
            if (!bounds.Contains(world))
                continue;

            var lift = new Vector2(0f, _sprite.GetLocalBounds((uid, sprite)).Height / 2f + HeadMargin);
            var side = table.Sides[wrestler.Side];
            var sequence = SharedArmWrestlingSystem.Sequence(table);
            var fumble = FumbleAge(uid, side.Fumbles);
            var size = new Vector2(sequence.Length * keys.Width + keys.Cap * 2, keys.Height) * unit;
            var shake = fumble < 1f && !steady
                ? MathF.Sin(fumble * ShakeRate) * (1f - fumble) * ShakePixels * unit
                : 0f;

            Vector2 corner;
            if (screen)
            {
                handle.SetTransform(Matrix3x2.Identity);
                var head = Vector2.Transform(world + (-eye).RotateVec(lift),
                    args.ViewportControl!.GetWorldToScreenMatrix());
                corner = (head + new Vector2(shake - size.X / 2f, -size.Y)).Rounded();
            }
            else
            {
                handle.SetTransform(Matrix3x2.Multiply(Matrix3Helpers.CreateRotation(-eye),
                    Matrix3Helpers.CreateTranslation(world)));
                corner = lift + new Vector2(shake - size.X / 2f, size.Y);
            }

            DrawRow(args, keys, corner, unit, sequence, side.Progress, fumble < 1f);
        }

        handle.UseShader(null);
        handle.SetTransform(Matrix3x2.Identity);
    }

    private float FumbleAge(EntityUid uid, int fumbles)
    {
        var now = _timing.RealTime;
        var known = _fumbles.TryGetValue(uid, out var seen);
        if (!known || seen.Fumbles != fumbles)
        {
            seen = (fumbles, known && fumbles > seen.Fumbles ? now : null);
            _fumbles[uid] = seen;
        }

        if (seen.Time is not { } time)
            return 1f;

        return Math.Min(1f, (float) ((now - time) / FumbleFlash));
    }

    private static void DrawRow(in OverlayDrawArgs args,
        KeySheet keys,
        Vector2 corner,
        float unit,
        Direction[] sequence,
        int progress,
        bool fumbling)
    {
        var caps = SheetColumns * keys.Width;
        Blit(args, keys, corner, unit, caps, 0, keys.Cap);
        var step = new Vector2(keys.Width * unit, 0f);
        var first = corner + new Vector2(keys.Cap * unit, 0f);
        for (var index = 0; index < sequence.Length; index++)
        {
            var state = KeyState.Pending;
            if (fumbling)
                state = KeyState.Fumbled;
            else if (index < progress)
                state = KeyState.Entered;
            else if (index == progress)
                state = KeyState.Next;

            Blit(args, keys, first + step * index, unit, Column(sequence[index]) * keys.Width, (int) state, keys.Width);
        }

        Blit(args, keys, first + step * sequence.Length, unit, caps + keys.Cap, 0, keys.Cap);
    }

    private static void Blit(in OverlayDrawArgs args,
        KeySheet keys,
        Vector2 corner,
        float unit,
        int left,
        int row,
        int width)
    {
        var region = UIBox2.FromDimensions(left, row * keys.Height, width, keys.Height);
        var size = region.Size * unit;
        if (args.Space == OverlaySpace.ScreenSpace)
        {
            args.ScreenHandle.DrawTextureRectRegion(keys.Texture, UIBox2.FromDimensions(corner, size), region);
            return;
        }

        var quad = Box2.FromDimensions(corner - new Vector2(0f, size.Y), size);
        args.WorldHandle.DrawTextureRectRegion(keys.Texture, quad, subRegion: region);
    }

    private static int Column(Direction direction)
    {
        return direction switch
        {
            Direction.South => 1,
            Direction.West => 2,
            Direction.East => 3,
            _ => 0,
        };
    }

    private readonly record struct KeySheet(Texture Texture, int Width, int Height, int Cap);

    private enum KeyState : byte
    {
        Pending,
        Next,
        Entered,
        Fumbled,
    }
}
