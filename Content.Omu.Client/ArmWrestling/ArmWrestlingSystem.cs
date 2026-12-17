// SPDX-License-Identifier: MIT

using System.Numerics;
using Content.Client.Interaction;
using Content.Client.Rotation;
using Content.Omu.Shared.ArmWrestling;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Rotation;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.Map;
using static Robust.Shared.Input.Binding.PointerInputCmdHandler;

namespace Content.Omu.Client.ArmWrestling;

public sealed class ArmWrestlingSystem : SharedArmWrestlingSystem
{
    [Dependency] private readonly IEyeManager _eye = default!;
    [Dependency] private readonly IOverlayManager _overlay = default!;
    [Dependency] private readonly AnimationPlayerSystem _animation = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly RotationVisualizerSystem _rotation = default!;
    [Dependency] private readonly SpriteSystem _sprite = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    private const float LeanRate = 8f;
    private const float CountdownDrop = 0.45f;
    private const string RotateAnimation = "rotate";

    private static readonly TimeSpan GoWindow = TimeSpan.FromSeconds(0.5);

    private ArmWrestlingOverlay _rows = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ArmWrestlerComponent, AppearanceChangeEvent>(OnWrestlerAppearance,
            after: [typeof(RotationVisualizerSystem)]);
        SubscribeLocalEvent<ArmWrestlerComponent, ComponentStartup>(OnWrestlerStartup);
        SubscribeLocalEvent<ArmWrestlerComponent, ComponentRemove>(OnWrestlerRemove);

        CommandBinds.Builder
            .BindBefore(EngineKeyFunctions.Use,
                new PointerInputCmdHandler(OnUse, outsidePrediction: true),
                typeof(SharedInteractionSystem),
                typeof(DragDropSystem))
            .Register<ArmWrestlingSystem>();

        _rows = new ArmWrestlingOverlay();
        _overlay.AddOverlay(_rows);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        CommandBinds.Unregister<ArmWrestlingSystem>();
        _overlay.RemoveOverlay(_rows);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var step = Math.Min(1f, frameTime * LeanRate);
        using var query = EntityQueryEnumerator<ArmWrestlerComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out var wrestler, out var sprite))
        {
            if (!TryComp<ArmWrestlingTableComponent>(wrestler.Table, out var table))
                continue;

            var theta = sprite.Rotation.Theta;
            var facing = (_transform.GetWorldRotation(wrestler.Table) + _eye.CurrentEye.Rotation).GetCardinalDir();
            var lean = facing is Direction.South or Direction.West ? table.Balance : -table.Balance;
            var target = wrestler.RestRotation.Theta + table.MaxLean.Theta * lean;
            _sprite.SetRotation((uid, sprite), new Angle(theta + (target - theta) * step));
        }

        using var tables = EntityQueryEnumerator<ArmWrestlingTableComponent>();
        while (tables.MoveNext(out var uid, out var table))
        {
            Count((uid, table));
        }
    }

    private void Count(Entity<ArmWrestlingTableComponent> ent)
    {
        if (ent.Comp.Round != 1 || ent.Comp.RoundStart is not { } start)
        {
            ent.Comp.Announced = -1;
            return;
        }

        var left = Math.Max(0, (int) Math.Ceiling((start - Timing.CurTime).TotalSeconds));
        if (left == ent.Comp.Announced)
            return;

        ent.Comp.Announced = left;
        if (Timing.CurTime > start + GoWindow)
            return;

        var message = left > 0
            ? Loc.GetString("arm-wrestling-countdown", ("count", left))
            : Loc.GetString("arm-wrestling-go");
        var turn = _transform.GetWorldRotation(ent) + _eye.CurrentEye.Rotation;
        var below = new EntityCoordinates(ent, (-turn).RotateVec(new Vector2(0f, -CountdownDrop)));
        Popup.PopupCoordinates(message, below, PopupType.Medium);
    }

    private bool OnUse(in PointerInputCmdArgs args)
    {
        if (!Timing.IsFirstTimePredicted
            || args.Session?.AttachedEntity is not { } user
            || !HasComp<ArmWrestlerComponent>(user))
        {
            return false;
        }

        EntityManager.RaisePredictiveEvent(new ArmWrestlingLeaveEvent());
        return true;
    }

    private void OnWrestlerAppearance(Entity<ArmWrestlerComponent> ent, ref AppearanceChangeEvent args)
    {
        _animation.Stop(ent.Owner, RotateAnimation);
    }

    private void OnWrestlerStartup(Entity<ArmWrestlerComponent> ent, ref ComponentStartup args)
    {
        if (TryComp<RotationVisualsComponent>(ent, out var visuals))
            ent.Comp.RestRotation = visuals.VerticalRotation;
        else if (TryComp<SpriteComponent>(ent, out var sprite))
            ent.Comp.RestRotation = sprite.Rotation;
    }

    private void OnWrestlerRemove(Entity<ArmWrestlerComponent> ent, ref ComponentRemove args)
    {
        _rows.Forget(ent);
        if (TerminatingOrDeleted(ent) || !TryComp<SpriteComponent>(ent, out var sprite))
            return;

        if (!TryComp<RotationVisualsComponent>(ent, out var visuals))
        {
            _sprite.SetRotation((ent, sprite), ent.Comp.RestRotation);
            return;
        }

        var down = _appearance.TryGetData<RotationState>(ent, RotationVisuals.RotationState, out var state)
                   && state == RotationState.Horizontal;
        _rotation.AnimateSpriteRotation(ent,
            sprite,
            down ? visuals.HorizontalRotation : visuals.VerticalRotation,
            visuals.AnimationTime);
    }
}
