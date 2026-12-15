// SPDX-License-Identifier: MIT

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Content.Omu.Client.Billiards.UI;
using Content.Omu.Shared.Billiards;
using Content.Shared.Humanoid;
using Content.Shared.Popups;
using Content.Shared.Sound.Components;
using Content.Shared.Speech;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Omu.Client.Billiards;

public sealed class BilliardsTableSystem : SharedBilliardsTableSystem
{
    public const float Apron = 0.175f;

    private const float Rail = 0.2f;
    private const float TableLength = BilliardsSimulation.Length + Rail * 2f;
    private const float ContactSoundInterval = 0.08f;
    private const float ItemSoundInterval = 0.3f;
    private const float ItemSoundVariation = 0.04f;
    private const float SpriteMargin = 1.35f;
    private const float SpritePixelsPerUnit = 40f;
    private const float MetersPerUnit = SpritePixelsPerUnit / EyeManager.PixelsPerMeter;
    private const float ItemSize = 0.375f;
    private const float CueLength = 0.95f;
    private const float CueTipGap = BilliardsSimulation.BallRadius + 0.015f;
    private const float CueDrawBack = 0.35f;

    public static readonly Vector2 SpriteSize = new(TableLength, TableLength + Apron);

    private static readonly ProtoId<ShaderPrototype> Shader = "BilliardsBalls";
    private static readonly Vector2 Hidden = new(-10f, -10f);
    private static readonly Vector2 Felt = new(BilliardsSimulation.Length, BilliardsSimulation.Width);
    private static readonly Vector2 SpriteExtent = Felt + new Vector2(SpriteMargin * 2f);
    private static readonly Vector2 BallLayerScale = SpriteExtent / SpriteSize;
    private static readonly AudioParams ContactAudio = AudioParams.Default.WithVolume(-6f).WithVariation(0.15f);

    [Dependency] private readonly IPrototypeManager _prototype = default!;
    [Dependency] private readonly IEyeManager _eye = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SpriteSystem _sprite = default!;
    [Dependency] private readonly IPlayerManager _player = default!;
    [Dependency] private readonly IOverlayManager _overlay = default!;

    private readonly Dictionary<EntityUid, Display> _displays = [];
    private readonly HashSet<EntityUid> _rolling = [];

    private BilliardsItemOverlay _items = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BilliardsTableComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<BilliardsTableComponent, AfterAutoHandleStateEvent>(OnState);

        _items = new BilliardsItemOverlay();
        _overlay.AddOverlay(_items);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _overlay.RemoveOverlay(_items);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        _items.Sprites.Clear();
        using var query = EntityQueryEnumerator<BilliardsTableComponent, SpriteComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var table, out var sprite, out var xform))
        {
            if (!_displays.TryGetValue(uid, out var display))
            {
                if (!_sprite.LayerMapTryGet((uid, sprite), BilliardsTableLayers.Balls, out var layer, false))
                    continue;

                display = new Display(_prototype.Index(Shader).InstanceUnique(), table.Shots);
                display.Shader.SetParameter("extent", SpriteExtent);
                display.Shader.SetParameter("flipped", 0f);
                display.Shader.SetParameter("stage", 0f);
                display.Shader.SetParameter("background", 0f);
                display.Shader.SetParameter("guideNormal", Vector2.Zero);
                _displays.Add(uid, display);
                sprite.LayerSetShader(layer, display.Shader);
                _sprite.LayerSetScale((uid, sprite), layer, BallLayerScale);
            }

            display.BallItem = ItemSlots.GetItemOrNull(uid, table.BallSlot);
            Animate((uid, table), display, frameTime);

            var (position, rotation) = _transform.GetWorldPositionRotation(xform);
            var facing = (rotation + _eye.CurrentEye.Rotation).GetCardinalDir();
            var feltShift = (-facing.ToAngle()).RotateVec(new Vector2(0f, Apron / 2f));
            display.Shader.SetParameter("origin", new Vector2(-SpriteMargin) - feltShift);

            var cueBall = display.Balls[BilliardsSimulation.CueBall];
            if (display.BallItem is { } ball && cueBall != Hidden)
            {
                _items.Sprites.Add(new BilliardsItemSprite(ball,
                    xform.MapID,
                    position + rotation.RotateVec(ToLocal(cueBall, feltShift)),
                    null,
                    rotation + display.Heading.ToWorldAngle(),
                    BallScale(ball) * MetersPerUnit));
            }

            var pull = IsAiming((uid, table)) ? table.AimPower : -1f;
            if (pull >= 0f
                && table.Aimer is { } aimer
                && TryGetItemCue(table, aimer, out var cue, out var tip))
            {
                var center = CueCenter(cueBall, table.AimDirection, pull);
                var turn = rotation + table.AimDirection.ToAngle() - tip;
                _items.Sprites.Add(new BilliardsItemSprite(cue,
                    xform.MapID,
                    position + rotation.RotateVec(ToLocal(center, feltShift)),
                    turn,
                    turn,
                    CueScale(cue, tip) * MetersPerUnit));
                pull = -1f;
            }

            ApplyShader(display, display.Shader, display.Balls, table.AimDirection, pull, 0f);
        }
    }

    public static Vector2 CueCenter(Vector2 cueBall, Vector2 direction, float pull)
    {
        return cueBall - direction * (CueTipGap + pull * CueDrawBack + CueLength / 2f);
    }

    public bool TryGetBallItem(EntityUid uid, out EntityUid item, out Direction facing)
    {
        item = EntityUid.Invalid;
        facing = Direction.South;
        if (_displays.GetValueOrDefault(uid) is not { BallItem: { } ball } display)
            return false;

        item = ball;
        facing = display.Heading.ToWorldAngle().GetDir();
        return true;
    }

    public bool TryGetItemCue(BilliardsTableComponent table, EntityUid user, out EntityUid cue, out Angle tip)
    {
        cue = HeldCue(table, user) ?? EntityUid.Invalid;
        tip = Angle.Zero;
        return cue.IsValid() && TryGetCueTip(table, cue, out tip);
    }

    public float BallScale(EntityUid item)
    {
        var bounds = SpriteBounds(item);
        return ItemSize / MathF.Max(bounds.Width, bounds.Height);
    }

    public float CueScale(EntityUid item, Angle tip)
    {
        var bounds = SpriteBounds(item);
        var axis = tip.ToVec();
        return CueLength / (MathF.Abs(axis.X) * bounds.Width + MathF.Abs(axis.Y) * bounds.Height);
    }

    public bool TryGetBalls(EntityUid uid, [NotNullWhen(true)] out Vector2[]? balls)
    {
        balls = _displays.GetValueOrDefault(uid)?.Balls;
        return balls != null;
    }

    public bool TryApplyShader(EntityUid uid,
        ShaderInstance shader,
        Vector2[] balls,
        Vector2 direction,
        float pull,
        float guide)
    {
        if (!_displays.TryGetValue(uid, out var display))
            return false;

        ApplyShader(display, shader, balls, direction, pull, guide);
        return true;
    }

    protected override void UpdateUi(Entity<BilliardsTableComponent> ent)
    {
        if (UserInterface.TryGetOpenUi(ent.Owner, BilliardsUiKey.Key, out var bui))
            bui.Update();
    }

    private static void ApplyShader(Display display,
        ShaderInstance shader,
        Vector2[] balls,
        Vector2 direction,
        float pull,
        float guide)
    {
        shader.SetParameter("balls", balls);
        shader.SetParameter("spinAxis", display.SpinAxis);
        shader.SetParameter("spinTurn", display.SpinTurn);
        shader.SetParameter("cueDirection", direction);
        shader.SetParameter("cuePull", pull);
        shader.SetParameter("guideLength", guide);
        shader.SetParameter("hideCueBall", display.BallItem != null ? 1f : 0f);
    }

    private static Vector2 ToLocal(Vector2 point, Vector2 feltShift)
    {
        return (point - Felt / 2f + feltShift) * MetersPerUnit;
    }

    private Box2 SpriteBounds(EntityUid item)
    {
        if (!TryComp<SpriteComponent>(item, out var sprite))
            return Box2.UnitCentered;

        var bounds = _sprite.GetLocalBounds((item, sprite));
        return bounds.Width > 0f && bounds.Height > 0f ? bounds : Box2.UnitCentered;
    }

    private SoundSpecifier? BallSound(BilliardsTableComponent table, EntityUid item)
    {
        if (CompOrNull<BilliardsCueBallComponent>(item)?.Sound is { } chosen)
            return chosen;

        if (ListedBallSound(table, item) is { } listed)
            return listed;

        if (HasComp<HumanoidAppearanceComponent>(item))
            return table.BodySound;

        if (CompOrNull<EmitSoundOnThrowComponent>(item)?.Sound is { } thrown)
            return thrown;

        if (CompOrNull<SpeechComponent>(item)?.SpeechSounds is { } voice)
            return _prototype.Index(voice).SaySound;

        return CompOrNull<EmitSoundOnUseComponent>(item)?.Sound;
    }

    private static void Roll(Display display, int ball, Vector2 travel)
    {
        var distance = travel.Length();
        if (distance <= 0f)
            return;

        var axis = new Vector3(-travel.Y, travel.X, 0f) / distance;
        var turn = Quaternion.CreateFromAxisAngle(axis, distance / BilliardsSimulation.BallRadius);
        var spin = Quaternion.Normalize(turn * display.Spins[ball]);

        display.Spins[ball] = spin;
        display.SpinAxis[ball] = new Vector2(spin.X, spin.Y);
        display.SpinTurn[ball] = new Vector2(spin.Z, spin.W);
    }

    private void OnShutdown(Entity<BilliardsTableComponent> ent, ref ComponentShutdown args)
    {
        _rolling.Remove(ent);
        if (_displays.Remove(ent, out var display))
            display.Shader.Dispose();
    }

    private void OnState(Entity<BilliardsTableComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        var settled = false;
        if (ent.Comp.ShotEnd != null)
            _rolling.Add(ent);
        else
            settled = _rolling.Remove(ent);

        UpdateUi(ent);

        if (settled)
            AnnounceTurn(ent);
    }

    private void AnnounceTurn(Entity<BilliardsTableComponent> ent)
    {
        var table = ent.Comp;
        UserInterface.TryGetOpenUi<BilliardsBoundUserInterface>(ent.Owner, BilliardsUiKey.Key, out var bui);

        if (table.Mode == BilliardsMode.Freeplay)
        {
            if (table.BallInHand)
                bui?.ShowTurnCallout(true);

            return;
        }

        if (_player.LocalEntity is not { } user
            || table.Finished
            || table.Turn >= table.Players.Count
            || table.Players[table.Turn].Entity != GetNetEntity(user)
            || (table.Players.Count == 1 && !table.BallInHand))
        {
            return;
        }

        if (bui != null)
            bui.ShowTurnCallout(table.BallInHand);
        else
            Popup.PopupEntity(Loc.GetString("billiards-popup-your-turn"), user, user, PopupType.Large);
    }

    private void Animate(Entity<BilliardsTableComponent> ent, Display display, float frameTime)
    {
        var table = ent.Comp;
        if (table.Balls.Count != BilliardsSimulation.BallCount)
        {
            Array.Fill(display.Balls, Hidden);
            return;
        }

        if (table.ShotEnd == null)
        {
            display.Simulation = null;
            display.Shots = table.Shots;

            for (var ball = 0; ball < BilliardsSimulation.BallCount; ball++)
            {
                display.Balls[ball] = table.Balls[ball].Pocketed ? Hidden : table.Balls[ball].Position;
            }

            return;
        }

        if (display.Simulation is not { } simulation
            || display.Shots != table.Shots
            || display.Velocity != table.ShotVelocity)
        {
            var seenFromStart = display.Shots != table.Shots;
            simulation = new BilliardsSimulation(table.Balls, table.ShotVelocity);
            display.Simulation = simulation;
            display.Shots = table.Shots;
            display.Velocity = table.ShotVelocity;
            display.NextContactSound = 0f;
            display.NextItemSound = 0f;
            display.Elapsed = seenFromStart || table.ShotStart is not { } start
                ? 0f
                : (float) (Timing.CurTime - start).TotalSeconds;
            simulation.AdvanceTo(display.Elapsed);
            display.Contacts = simulation.Contacts;
            display.CueContacts = simulation.CueContacts;
        }

        display.Elapsed += frameTime;
        simulation.AdvanceTo(display.Elapsed);

        for (var ball = 0; ball < BilliardsSimulation.BallCount; ball++)
        {
            if (simulation.Pocketed[ball])
            {
                display.Balls[ball] = Hidden;
                continue;
            }

            var travel = simulation.Positions[ball] - display.Balls[ball];
            if (display.Balls[ball] != Hidden)
                Roll(display, ball, travel);

            if (ball == BilliardsSimulation.CueBall && display.Balls[ball] != Hidden && travel != Vector2.Zero)
                display.Heading = travel;

            display.Balls[ball] = simulation.Positions[ball];
        }

        if (simulation.CueContacts != display.CueContacts)
        {
            display.CueContacts = simulation.CueContacts;
            if (display.Elapsed >= display.NextItemSound
                && display.BallItem is { } item
                && BallSound(table, item) is { } sound)
            {
                display.NextItemSound = display.Elapsed + ItemSoundInterval;
                _audio.PlayEntity(sound, Filter.Local(), ent, false, sound.Params.WithVariation(ItemSoundVariation));
            }
        }

        if (simulation.Contacts == display.Contacts)
            return;

        display.Contacts = simulation.Contacts;
        if (display.Elapsed < display.NextContactSound)
            return;

        display.NextContactSound = display.Elapsed + ContactSoundInterval;
        _audio.PlayEntity(table.ContactSound, Filter.Local(), ent, false, ContactAudio);
    }

    private sealed class Display
    {
        public readonly ShaderInstance Shader;
        public readonly Vector2[] Balls = new Vector2[BilliardsSimulation.BallCount];
        public readonly Quaternion[] Spins = new Quaternion[BilliardsSimulation.BallCount];
        public readonly Vector2[] SpinAxis = new Vector2[BilliardsSimulation.BallCount];
        public readonly Vector2[] SpinTurn = new Vector2[BilliardsSimulation.BallCount];
        public BilliardsSimulation? Simulation;
        public EntityUid? BallItem;
        public Vector2 Heading = -Vector2.UnitY;
        public Vector2 Velocity;
        public int Shots;
        public int Contacts;
        public int CueContacts;
        public float Elapsed;
        public float NextContactSound;
        public float NextItemSound;

        public Display(ShaderInstance shader, int shots)
        {
            Shader = shader;
            Shots = shots;
            Array.Fill(Spins, Quaternion.Identity);
            Array.Fill(SpinTurn, Vector2.UnitY);
        }
    }
}
