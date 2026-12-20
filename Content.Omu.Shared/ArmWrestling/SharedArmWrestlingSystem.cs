// SPDX-License-Identifier: MIT

using System.Numerics;
using Content.Shared.ActionBlocker;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Events;
using Content.Shared.Popups;
using Content.Shared.Random.Helpers;
using Content.Shared.Stunnable;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Input;
using Robust.Shared.Input.Binding;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Omu.Shared.ArmWrestling;

public abstract class SharedArmWrestlingSystem : EntitySystem
{
    [Dependency] protected readonly IGameTiming Timing = default!;
    [Dependency] protected readonly SharedPopupSystem Popup = default!;
    [Dependency] protected readonly SharedAudioSystem Audio = default!;
    [Dependency] private readonly ActionBlockerSystem _blocker = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly RotateToFaceSystem _rotateToFace = default!;
    [Dependency] private readonly SharedStunSystem _stun = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    protected const int West = 0;
    protected const int East = 1;

    private static readonly Direction[] Arrows = [Direction.North, Direction.South, Direction.West, Direction.East];
    private static readonly int[] MajorScale = [0, 2, 4, 5, 7, 9, 11, 12];

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ArmWrestlingTableComponent, InteractHandEvent>(OnInteractHand);
        SubscribeLocalEvent<ArmWrestlingTableComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<ArmWrestlingTableComponent, ComponentShutdown>(OnTableShutdown);
        SubscribeLocalEvent<ArmWrestlerComponent, ComponentShutdown>(OnWrestlerShutdown);
        SubscribeLocalEvent<ArmWrestlerComponent, UpdateCanMoveEvent>(OnMoveAttempt);
        SubscribeLocalEvent<ArmWrestlerComponent, ChangeDirectionAttemptEvent>(OnTurnAttempt);
        SubscribeLocalEvent<ArmWrestlerComponent, AttackAttemptEvent>(OnAttackAttempt);
        SubscribeLocalEvent<ArmWrestlerComponent, KnockDownAttemptEvent>(OnKnockDownAttempt);
        SubscribeAllEvent<ArmWrestlingLeaveEvent>(OnLeave);

        CommandBinds.Builder
            .Bind(EngineKeyFunctions.MoveUp, new ArrowInputCmdHandler(this, Direction.North))
            .Bind(EngineKeyFunctions.MoveDown, new ArrowInputCmdHandler(this, Direction.South))
            .Bind(EngineKeyFunctions.MoveLeft, new ArrowInputCmdHandler(this, Direction.West))
            .Bind(EngineKeyFunctions.MoveRight, new ArrowInputCmdHandler(this, Direction.East))
            .Register<SharedArmWrestlingSystem>();
    }

    public override void Shutdown()
    {
        base.Shutdown();

        CommandBinds.Unregister<SharedArmWrestlingSystem>();
    }

    public static Direction[] Sequence(ArmWrestlingTableComponent table)
    {
        var random = new System.Random(table.Seed);
        for (var earlier = (table.Round - 1) * table.MaxLength; earlier > 0; earlier--)
        {
            random.Next(Arrows.Length);
        }

        var sequence = new Direction[Math.Min(table.StartLength + table.Round - 1, table.MaxLength)];
        for (var index = 0; index < sequence.Length; index++)
        {
            sequence[index] = Arrows[random.Next(Arrows.Length)];
        }

        return sequence;
    }

    protected bool CanWrestle(EntityUid user)
    {
        return HasComp<ActorComponent>(user)
               && !_mobState.IsIncapacitated(user)
               && !HasComp<StunnedComponent>(user)
               && !HasComp<KnockedDownComponent>(user);
    }

    protected int? SideOf(EntityUid table, EntityUid user)
    {
        if (Transform(table).MapID != Transform(user).MapID)
            return null;

        var local = Vector2.Transform(_transform.GetWorldPosition(user), _transform.GetInvWorldMatrix(table));
        if (MathF.Abs(local.Y) >= 0.5f || MathF.Abs(local.X) is <= 0.5f or >= 1.5f)
            return null;

        return local.X < 0f ? West : East;
    }

    protected void Leave(Entity<ArmWrestlingTableComponent> ent, int side, EntityUid? user)
    {
        if (ent.Comp.RoundStart is { } start && (ent.Comp.Round > 1 || Timing.CurTime >= start))
            Finish(ent, 1 - side, user, "arm-wrestling-concede");
        else
            Drop(ent, side, user);
    }

    protected void Drop(Entity<ArmWrestlingTableComponent> ent, int side, EntityUid? user)
    {
        if (ent.Comp.RoundStart != null)
        {
            Popup.PopupPredicted(Loc.GetString("arm-wrestling-called-off"), ent, user, PopupType.Medium);
            Clear(ent);
            return;
        }

        TryGetEntity(ent.Comp.Sides[side].Wrestler, out var wrestler);
        ent.Comp.Sides[side] = new ArmWrestlingSide();
        Dirty(ent);

        if (wrestler != null)
            RemComp<ArmWrestlerComponent>(wrestler.Value);
    }

    private void Clear(Entity<ArmWrestlingTableComponent> ent)
    {
        var wrestlers = new List<EntityUid>();
        for (var index = 0; index < ent.Comp.Sides.Count; index++)
        {
            if (TryGetEntity(ent.Comp.Sides[index].Wrestler, out var wrestler))
                wrestlers.Add(wrestler.Value);

            ent.Comp.Sides[index] = new ArmWrestlingSide();
        }

        ent.Comp.Round = 0;
        ent.Comp.Balance = 0f;
        ent.Comp.RoundStart = null;
        if (ent.Comp.LifeStage <= ComponentLifeStage.Running)
            Dirty(ent);

        foreach (var wrestler in wrestlers)
        {
            RemComp<ArmWrestlerComponent>(wrestler);
        }
    }

    private void Start(Entity<ArmWrestlingTableComponent> ent, EntityUid user, EntityUid rival)
    {
        ent.Comp.Seed = SharedRandomExtensions.HashCodeCombine((int) Timing.CurTick.Value, GetNetEntity(ent).Id);
        ent.Comp.Round = 1;
        ent.Comp.Balance = 0f;
        ent.Comp.RoundStart = Timing.CurTime + ent.Comp.Countdown;
        Popup.PopupPredicted(Loc.GetString("arm-wrestling-start",
                ("user", Identity.Entity(user, EntityManager)),
                ("rival", Identity.Entity(rival, EntityManager))),
            ent,
            user,
            PopupType.Medium);
    }

    protected void Finish(Entity<ArmWrestlingTableComponent> ent, int winner, EntityUid? user, string message)
    {
        TryGetEntity(ent.Comp.Sides[winner].Wrestler, out var champion);
        TryGetEntity(ent.Comp.Sides[1 - winner].Wrestler, out var loser);
        Clear(ent);

        if (champion == null || loser == null)
            return;

        Popup.PopupPredicted(Loc.GetString(message,
                ("winner", Identity.Entity(champion.Value, EntityManager)),
                ("loser", Identity.Entity(loser.Value, EntityManager))),
            ent,
            user,
            PopupType.Medium);
        Audio.PlayPredicted(ent.Comp.WinSound, ent, user);
        if (!_stun.TryKnockdown(loser.Value, ent.Comp.KnockdownTime))
            _stun.TryUpdateStunDuration(loser.Value, ent.Comp.KnockdownTime);
    }

    private void OnInteractHand(Entity<ArmWrestlingTableComponent> ent, ref InteractHandEvent args)
    {
        if (!args.Handled)
            args.Handled = TrySit(ent, args.User);
    }

    private void OnActivate(Entity<ArmWrestlingTableComponent> ent, ref ActivateInWorldEvent args)
    {
        if (!args.Handled && !args.Complex)
            args.Handled = TrySit(ent, args.User);
    }

    private bool TrySit(Entity<ArmWrestlingTableComponent> ent, EntityUid user)
    {
        if (HasComp<ArmWrestlerComponent>(user)
            || !CanWrestle(user)
            || SideOf(ent, user) is not { } side
            || ent.Comp.Sides[side].Wrestler != null)
        {
            return false;
        }

        _rotateToFace.TryFaceCoordinates(user, _transform.GetWorldPosition(ent));

        var wrestler = EnsureComp<ArmWrestlerComponent>(user);
        wrestler.Table = ent;
        wrestler.Side = side;
        Dirty(user, wrestler);
        _blocker.UpdateCanMove(user);

        ent.Comp.Sides[side] = new ArmWrestlingSide { Wrestler = GetNetEntity(user) };
        if (TryGetEntity(ent.Comp.Sides[1 - side].Wrestler, out var rival))
        {
            Start(ent, user, rival.Value);
        }
        else
        {
            Popup.PopupPredicted(Loc.GetString("arm-wrestling-wait-self"),
                Loc.GetString("arm-wrestling-wait-others", ("user", Identity.Entity(user, EntityManager))),
                user,
                user);
        }

        Dirty(ent);
        return true;
    }

    private void OnArrow(ICommonSession? session, Direction direction, IFullInputCmdMessage message)
    {
        if (session?.AttachedEntity is not { } user
            || !TryComp<ArmWrestlerComponent>(user, out var wrestler)
            || !TryComp<ArmWrestlingTableComponent>(wrestler.Table, out var table)
            || table.RoundStart is not { } start
            || table.Sides[wrestler.Side].Finished != null)
        {
            return;
        }

        var pressed = PressTime(message, table.LateInputGrace);
        if (pressed < start)
            return;

        var side = table.Sides[wrestler.Side];
        var sequence = Sequence(table);
        if (sequence[side.Progress] != direction)
        {
            table.Sides[wrestler.Side] = side with { Progress = 0, Fumbles = side.Fumbles + 1 };
            Audio.PlayLocal(table.FumbleSound, user, user);
        }
        else
        {
            Audio.PlayLocal(table.KeySound,
                user,
                user,
                table.KeySound.Params.WithPitchScale(KeyPitch(side.Progress, sequence.Length)));
            var progress = side.Progress + 1;
            table.Sides[wrestler.Side] = side with
            {
                Progress = progress,
                Finished = progress < sequence.Length ? null : pressed,
            };
        }

        Dirty(wrestler.Table, table);
    }

    private TimeSpan PressTime(IFullInputCmdMessage message, TimeSpan grace)
    {
        var tickStart = Timing.InSimulation ? Timing.CurTime : Timing.CurTime - Timing.TickRemainder;
        var ticks = (long) message.Tick.Value - Timing.CurTick.Value + message.SubTick / (double) ushort.MaxValue;
        return tickStart + Timing.TickPeriod * Math.Clamp(ticks, -(grace / Timing.TickPeriod), 1d);
    }

    private static float KeyPitch(int progress, int length)
    {
        var top = MajorScale.Length - 1;
        var step = MajorScale[(int) MathF.Round(progress * top / (float) Math.Max(1, length - 1))];
        return MathF.Pow(2f, step / 12f);
    }

    private void OnLeave(ArmWrestlingLeaveEvent msg, EntitySessionEventArgs args)
    {
        if (args.SenderSession.AttachedEntity is not { } user
            || !TryComp<ArmWrestlerComponent>(user, out var wrestler)
            || !TryComp<ArmWrestlingTableComponent>(wrestler.Table, out var table))
        {
            return;
        }

        Leave((wrestler.Table, table), wrestler.Side, user);
    }

    private void OnTableShutdown(Entity<ArmWrestlingTableComponent> ent, ref ComponentShutdown args)
    {
        if (!Timing.ApplyingState)
            Clear(ent);
    }

    private void OnWrestlerShutdown(Entity<ArmWrestlerComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent))
            _blocker.UpdateCanMove(ent);

        if (Timing.ApplyingState
            || !TryComp<ArmWrestlingTableComponent>(ent.Comp.Table, out var table)
            || table.Sides[ent.Comp.Side].Wrestler != GetNetEntity(ent))
        {
            return;
        }

        table.Sides[ent.Comp.Side] = new ArmWrestlingSide();
        Drop((ent.Comp.Table, table), ent.Comp.Side, null);
    }

    private void OnMoveAttempt(Entity<ArmWrestlerComponent> ent, ref UpdateCanMoveEvent args)
    {
        if (ent.Comp.LifeStage <= ComponentLifeStage.Running)
            args.Cancel();
    }

    private void OnTurnAttempt(Entity<ArmWrestlerComponent> ent, ref ChangeDirectionAttemptEvent args)
    {
        args.Cancel();
    }

    private void OnAttackAttempt(Entity<ArmWrestlerComponent> ent, ref AttackAttemptEvent args)
    {
        args.Cancel();
    }

    private void OnKnockDownAttempt(Entity<ArmWrestlerComponent> ent, ref KnockDownAttemptEvent args)
    {
        if (!args.AutoStand)
            args.Cancelled = true;
    }

    private sealed class ArrowInputCmdHandler : InputCmdHandler
    {
        private readonly SharedArmWrestlingSystem _system;
        private readonly Direction _direction;

        public ArrowInputCmdHandler(SharedArmWrestlingSystem system, Direction direction)
        {
            _system = system;
            _direction = direction;
        }

        public override bool HandleCmdMessage(IEntityManager entManager,
            ICommonSession? session,
            IFullInputCmdMessage message)
        {
            if (message.State == BoundKeyState.Down)
                _system.OnArrow(session, _direction, message);

            return false;
        }
    }
}
