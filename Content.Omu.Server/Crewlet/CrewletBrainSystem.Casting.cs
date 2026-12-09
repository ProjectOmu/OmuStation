// SPDX-License-Identifier: MIT

using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Actions.Events;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.Humanoid;
using Content.Shared.Magic.Events;
using Content.Shared.Mind;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Omu.Server.Crewlet;

public sealed partial class CrewletBrainSystem
{
    private const float AimRadius = 0.6f;

    private readonly HashSet<Entity<HumanoidAppearanceComponent>> _aimed = new();

    private void InitializeCasting()
    {
        SubscribeLocalEvent<ActionComponent, ActionPerformedEvent>(OnActionPerformed);

        EntityManager.EventBus.SubscribeLocalEvent<CrewletCastComponent, BeforeCastSpellEvent>(OnBeforeCast,
            typeof(CrewletCastComponent),
            after: [typeof(EntitySystem)]);
        Subs.RegisterUnsubscription(
            EntityManager.EventBus.UnsubscribeLocalEvent<CrewletCastComponent, BeforeCastSpellEvent>);
    }

    private static void OnBeforeCast(Entity<CrewletCastComponent> ent, ref BeforeCastSpellEvent args)
    {
        args.Cancelled = false;
    }

    private void OnActionPerformed(Entity<ActionComponent> ent, ref ActionPerformedEvent args)
    {
        var performer = args.Performer;
        if (!_ownerQuery.TryComp(performer, out var owner)
            || (ent.Comp.Container is { } source && source != performer && !HasComp<MindComponent>(source))
            || _actions.GetEvent(ent) is not { } ev)
            return;

        var target = ev switch
        {
            EntityTargetActionEvent pointed => pointed.Target,
            WorldTargetActionEvent { Entity: { } clicked } => clicked,
            WorldTargetActionEvent world when world.Target.IsValid(EntityManager)
                => StandingAt(world.Target, performer),
            _ => performer,
        };

        if (target is not { } subject)
        {
            Witness((performer, owner), CrewletToolAction.Floor, null, performer, ability: ent);
            return;
        }

        var action = subject == performer ? CrewletToolAction.Self : CrewletToolAction.Cast;
        Witness((performer, owner), action, null, subject, ability: ent);
    }

    private EntityUid? StandingAt(EntityCoordinates spot, EntityUid performer)
    {
        _aimed.Clear();
        _lookup.GetEntitiesInRange(spot, AimRadius, _aimed);

        EntityUid? standing = null;
        foreach (var person in _aimed)
        {
            if (person.Owner == performer)
                continue;

            standing = person;
            break;
        }

        _aimed.Clear();
        return standing;
    }

    private bool Learnable(Entity<CrewletBrainComponent> ent, EntityUid action, EntProtoId ability)
    {
        if (_actions.GetEvent(action) is not { } ev || ent.Comp.CastBlacklist.Contains(ev.GetType().Name))
            return false;

        foreach (var known in _actions.GetActions(ent))
        {
            if (!HasComp<CrewletCastComponent>(known) && PrototypeOf(known) == ability)
                return false;
        }

        return true;
    }

    private bool CastReady(CrewletBrainComponent brain, EntProtoId ability)
    {
        return !brain.Casts.TryGetValue(ability, out var copy)
            || _actions.GetAction(copy, false) is not { } action
            || _actions.ValidAction(action);
    }

    private float CastReach(CrewletBrainComponent brain, EntProtoId ability)
    {
        if (!_proto.TryIndex(ability, out var prototype)
            || !prototype.TryGetComponent<TargetActionComponent>(out var aim, EntityManager.ComponentFactory)
            || aim.Range <= 0f)
            return brain.CastRange;

        return MathF.Min(aim.Range, brain.CastRange);
    }

    private bool Cast(Entity<CrewletBrainComponent> ent, EntProtoId ability)
    {
        var brain = ent.Comp;
        if (Copy(ent, ability) is not { } action || !_actions.ValidAction(action) || !Aim(ent, action))
            return false;

        if (!Unleash(ent, action))
        {
            _chat.TrySendInGameICMessage(ent,
                Loc.GetString(brain.FumbleText, ("action", action.Owner)),
                InGameICChatType.Emote,
                false);
            return true;
        }

        _adminLog.Add(LogType.Action,
            LogImpact.Medium,
            $"{ToPrettyString(ent):user} used {ToPrettyString(action):action} on "
            + $"{ToPrettyString(brain.ToolTarget):target}, learned from {ToPrettyString(brain.KnownOwner):subject}");
        return true;
    }

    private Entity<ActionComponent>? Copy(Entity<CrewletBrainComponent> ent, EntProtoId ability)
    {
        if (ent.Comp.Casts.TryGetValue(ability, out var known) && _actions.GetAction(known, false) is { } action)
            return action;

        if (_actions.AddAction(ent, ability) is not { } added)
            return null;

        AddComp<CrewletCastComponent>(added);
        ent.Comp.Casts[ability] = added;
        return _actions.GetAction(added);
    }

    private bool Aim(Entity<CrewletBrainComponent> ent, Entity<ActionComponent> action)
    {
        var brain = ent.Comp;
        var target = brain.ToolTarget ?? ent.Owner;
        switch (_actions.GetEvent(action))
        {
            case WorldTargetActionEvent world when brain.ToolAction == CrewletToolAction.Floor:
                if (!TryComp<WorldTargetActionComponent>(action, out var spotted)
                    || !_actions.ValidateWorldTarget(ent, brain.ToolSpot, (action.Owner, spotted)))
                    return false;

                world.Target = brain.ToolSpot;
                world.Entity = null;
                return true;
            case WorldTargetActionEvent:
                return TryComp<WorldTargetActionComponent>(action, out var aimed)
                    && _actions.ValidateWorldTarget(ent, Transform(target).Coordinates, (action.Owner, aimed))
                    && _actions.SetEventTarget(action, target);
            case EntityTargetActionEvent:
                return TryComp<EntityTargetActionComponent>(action, out var pointed)
                    && _actions.ValidateEntityTarget(ent, target, (action.Owner, pointed))
                    && _actions.SetEventTarget(action, target);
            default:
                return true;
        }
    }

    private bool Unleash(Entity<CrewletBrainComponent> ent, Entity<ActionComponent> action)
    {
        var attempt = new ActionAttemptEvent(ent);
        RaiseLocalEvent(action, ref attempt);
        if (attempt.Cancelled)
            return false;

        _actions.PerformAction(ent.Owner, action, predicted: false);
        return _actions.GetEvent(action) is { Handled: true };
    }
}
