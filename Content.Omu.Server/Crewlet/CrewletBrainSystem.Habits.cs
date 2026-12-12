// SPDX-License-Identifier: MIT

using System.Linq;
using System.Reflection;
using Content.Goobstation.Maths.FixedPoint;
using Content.Shared.Access.Components;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Clothing.Components;
using Content.Shared.Cuffs.Components;
using Content.Shared.DoAfter;
using Content.Shared.Emag.Components;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.VendingMachines;
using Content.Shared.Verbs;
using Content.Shared.Whitelist;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Omu.Server.Crewlet;

public sealed partial class CrewletBrainSystem
{
    private const CrewletFacts BondFacts = CrewletFacts.Liked | CrewletFacts.Disliked | CrewletFacts.Owner;

    private (EntityUid User, GameTick Tick) _useInHand;

    private void OnOwnerInteractHand(Entity<CrewletOwnerComponent> ent, ref UserInteractHandEvent args)
    {
        Witness(ent, CrewletToolAction.Hand, null, args.Target);
        NoticeRival(ent, args.Target);
    }

    private void OnOwnerInteractUsing(Entity<CrewletOwnerComponent> ent, ref UserInteractUsingEvent args)
    {
        Witness(ent, CrewletToolAction.Use, args.Used, args.Target);
    }

    private void OnActivateInWorld(ActivateInWorldEvent args)
    {
        if (_ownerQuery.TryComp(args.User, out var owner))
            Witness((args.User, owner), CrewletToolAction.Activate, null, args.Target);
    }

    private void OnUseInHand(UseInHandEvent args)
    {
        if (_ownerQuery.HasComp(args.User))
            _useInHand = (args.User, _timing.CurTick);
    }

    private void OnOwnerVerb(ExecuteVerbEvent args, EntitySessionEventArgs session)
    {
        if (session.SenderSession.AttachedEntity is not { } user
            || !_ownerQuery.TryComp(user, out var owner)
            || !TryGetEntity(args.Target, out var target)
            || target == user
            || !Watched((user, owner))
            || !_verbs.GetLocalVerbs(target.Value, user, args.RequestedVerb.GetType())
                .TryGetValue(args.RequestedVerb, out var verb)
            || verb.Disabled)
            return;

        var tool = verb is UtilityVerb ? _hands.GetActiveItem(user) : null;
        Witness((user, owner), CrewletToolAction.Verb, tool, target.Value, verb);
    }

    private bool OnOwnerAltUse(ICommonSession? session, EntityCoordinates coords, EntityUid uid)
    {
        if (session?.AttachedEntity is { } user
            && uid != user
            && _ownerQuery.TryComp(user, out var owner)
            && Exists(uid)
            && Watched((user, owner))
            && _verbs.GetLocalVerbs(uid, user, typeof(AlternativeVerb)).Min is { Disabled: false } verb)
            Witness((user, owner), CrewletToolAction.Verb, null, uid, verb);

        return false;
    }

    private void OnOwnerPress(BoundUserInterfaceMessageAttempt args)
    {
        if (args.Actor != args.Target
            && _ownerQuery.TryComp(args.Actor, out var owner)
            && Watched((args.Actor, owner)))
            Witness((args.Actor, owner), CrewletToolAction.Press, null, args.Target, press: args.Message);
    }

    private bool Watched(Entity<CrewletOwnerComponent> owner)
    {
        foreach (var uid in owner.Comp.Crewlets)
        {
            if (TryComp<CrewletBrainComponent>(uid, out var brain) && brain.Active && InSight((uid, brain), owner))
                return true;
        }

        return false;
    }

    private void OnOwnerContact(Entity<CrewletOwnerComponent> ent, ref ContactInteractionEvent args)
    {
        var tick = _timing.CurTick;
        if (_useInHand.User == ent.Owner && _useInHand.Tick == tick)
        {
            _useInHand = default;
            Witness(ent, CrewletToolAction.Self, args.Other, args.Other);
        }

        foreach (var uid in ent.Comp.Crewlets)
        {
            if (!TryComp<CrewletBrainComponent>(uid, out var brain))
                continue;

            var watches = brain.Watches;
            for (var i = 0; i < watches.Count; i++)
            {
                var watch = watches[i];
                if (watch.State != CrewletWatchState.Seen || watch.Tick != tick || watch.Target != args.Other)
                    continue;

                watch.Handled = true;
                if (Released(watch))
                    watch.Form = null;

                watches[i] = watch;
            }
        }
    }

    private void Witness(Entity<CrewletOwnerComponent> owner,
        CrewletToolAction action,
        EntityUid? tool,
        EntityUid target,
        Verb? verb = null,
        EntityUid? ability = null,
        BoundUserInterfaceMessage? press = null)
    {
        if (_crewletQuery.HasComp(owner) || PrototypeOf(target) == null)
            return;

        var verbType = verb?.GetType().Name ?? press?.GetType().Name;
        var verbName = verb == null ? Payload(press) : VerbName(verb);
        var form = tool is { } shape ? PrototypeOf(shape) : null;
        var made = MetaData(target).CreationTick;
        if (tool is { } source && MetaData(source).CreationTick > made)
            made = MetaData(source).CreationTick;

        var now = _timing.CurTime;
        var tick = _timing.CurTick;
        foreach (var uid in owner.Comp.Crewlets)
        {
            if (!TryComp<CrewletBrainComponent>(uid, out var brain) || !brain.Active)
                continue;

            var ent = new Entity<CrewletBrainComponent>(uid, brain);
            if (!InSight(ent, owner))
            {
                Retract(brain, tick, target);
                continue;
            }

            var covered = action == CrewletToolAction.Use && tool is { } used && Teach(brain, used, target);
            if (covered || !TryHabit(ent, action, tool, target, verbType, verbName, ability, out var key))
            {
                Retract(brain, tick, target);
                continue;
            }

            var expendable = verb != null
                || ability != null
                || press != null
                || _whitelist.IsWhitelistPass(brain.ExpendableTargets, target);
            var risky = verb != null && verb.Impact >= brain.RiskyImpact;
            var facts = Facts(ent, target);
            var state = tool is { } held && action != CrewletToolAction.Self ? ToolState(brain, held) : default;
            Note(brain,
                new CrewletWatch(key, owner, target, expendable, risky, facts, tick, now, state, form, tool, made)
                {
                    Press = press,
                });
        }
    }

    private static string? Payload(BoundUserInterfaceMessage? press)
    {
        if (press == null)
            return null;

        const BindingFlags declared = BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        var type = press.GetType();
        var fields = type.GetFields(declared).Select(field => field.GetValue(press));
        var properties = type.GetProperties(declared).Select(property => property.GetValue(press));
        return string.Join(" ", fields.Concat(properties));
    }

    private static bool Sent(CrewletWatch watch)
    {
        return watch.Press is not { } press || press.Actor == watch.Owner;
    }

    private bool Released(CrewletWatch watch)
    {
        return watch.Tool is { } tool && !TerminatingOrDeleted(tool) && !_hands.IsHolding(watch.Owner, tool);
    }

    private CrewletToolState ToolState(CrewletBrainComponent brain, EntityUid tool)
    {
        var active = TryComp<ItemToggleComponent>(tool, out var toggle) && toggle.Activated;
        if (!TryComp<SolutionContainerManagerComponent>(tool, out var manager))
            return new CrewletToolState(active, null);

        List<CrewletToolReagent>? reagents = null;
        foreach (var (name, solution) in _solutions.EnumerateSolutions((tool, manager)))
        {
            if (name == null)
                continue;

            foreach (var reagent in brain.FormReagents)
            {
                var soln = solution.Comp.Solution; // Omu - Wizden compatibility
                var quantity = soln.GetTotalPrototypeQuantity(reagent); // Omu - Wizden compatibility
                if (quantity <= FixedPoint2.Zero)
                    continue;

                reagents ??= new List<CrewletToolReagent>();
                reagents.Add(new CrewletToolReagent(name, reagent, quantity));
            }
        }

        return new CrewletToolState(active, reagents);
    }

    private static CrewletToolState Common(CrewletToolState kept, CrewletToolState seen)
    {
        var active = kept.Active && seen.Active;
        if (kept.Reagents == null || seen.Reagents == null)
            return new CrewletToolState(active, null);

        List<CrewletToolReagent>? reagents = null;
        foreach (var reagent in kept.Reagents)
        {
            foreach (var other in seen.Reagents)
            {
                if (other.Solution != reagent.Solution || other.Reagent != reagent.Reagent)
                    continue;

                reagents ??= new List<CrewletToolReagent>();
                reagents.Add(reagent with { Quantity = FixedPoint2.Min(reagent.Quantity, other.Quantity) });
            }
        }

        return new CrewletToolState(active, reagents);
    }

    private bool Teach(CrewletBrainComponent brain, EntityUid tool, EntityUid target)
    {
        var covered = false;
        for (var i = 0; i < brain.ToolUses.Count; i++)
        {
            var use = brain.ToolUses[i];
            if (!_whitelist.IsWhitelistPass(use.Tool, tool) || !_whitelist.IsWhitelistPass(use.Target, target))
                continue;

            covered = true;
            if (use.Taught)
                brain.TaughtUses.Add(i);
        }

        return covered;
    }

    private static void Note(CrewletBrainComponent brain, CrewletWatch watch)
    {
        var watches = brain.Watches;
        if (watches.Count > 0 && Pending(watches[^1], watch.Tick, watch.Target))
        {
            watches[^1] = watch;
            return;
        }

        foreach (var other in watches)
        {
            if (other.Key == watch.Key && other.Target == watch.Target)
                return;
        }

        if (watches.Count >= brain.MaxWatches)
            watches.RemoveAt(0);

        watches.Add(watch);
    }

    private static void Retract(CrewletBrainComponent brain, GameTick tick, EntityUid target)
    {
        var watches = brain.Watches;
        if (watches.Count > 0 && Pending(watches[^1], tick, target))
            watches.RemoveAt(watches.Count - 1);
    }

    private static bool Pending(CrewletWatch watch, GameTick tick, EntityUid target)
    {
        return watch.State == CrewletWatchState.Seen && !watch.Handled && watch.Tick == tick && watch.Target == target;
    }

    private bool TryHabit(Entity<CrewletBrainComponent> ent,
        CrewletToolAction action,
        EntityUid? tool,
        EntityUid target,
        string? verbType,
        string? verb,
        EntityUid? ability,
        out CrewletHabitKey key)
    {
        key = default;
        var seen = new CrewletHabitKey(action, null, null, verbType, verb, null, null, null);
        if (ability is { } learned)
        {
            if (PrototypeOf(learned) is not { } proto || !Learnable(ent, learned, proto))
                return false;

            seen = seen with { Ability = proto };
        }

        if (tool is { } used)
        {
            if (_virtualItemQuery.HasComp(used)
                || PrototypeOf(used) is not { } usedPrototype
                || !HabitTool(ent.Comp, action, used)
                || (action == CrewletToolAction.Use
                    && _mobStateQuery.HasComp(target)
                    && !_whitelist.IsWhitelistPass(ent.Comp.PersonTools, used)))
                return false;

            seen = GroupOf(ent.Comp.ToolGroups, used) is { } group
                ? seen with { ToolGroup = group }
                : seen with { Tool = usedPrototype };
        }

        return TryHabitKey(ent, seen, target, out key);
    }

    private bool HabitTool(CrewletBrainComponent brain, CrewletToolAction action, EntityUid tool)
    {
        if (_whitelist.IsWhitelistPass(brain.HabitToolBlacklist, tool))
            return false;

        return action != CrewletToolAction.Self
            || (!_whitelist.IsWhitelistPass(brain.HandUseBlacklist, tool)
                && !IsHorn(brain, tool)
                && !(TryComp<ClothingComponent>(tool, out var clothing) && clothing.QuickEquip));
    }

    private bool InnateTouch(EntityUid target)
    {
        return _strapQuery.HasComp(target)
            || (_popupQuery.HasComp(target) && (_mobStateQuery.HasComp(target) || _wallMountQuery.HasComp(target)));
    }

    private bool TryHabitKey(Entity<CrewletBrainComponent> ent,
        CrewletHabitKey seen,
        EntityUid target,
        out CrewletHabitKey key)
    {
        key = default;
        var brain = ent.Comp;
        if (seen.Action is CrewletToolAction.Self or CrewletToolAction.Floor)
        {
            key = seen;
            return Equipped(key);
        }

        if (target == ent.Owner
            || _crewletQuery.HasComp(target)
            || _container.IsEntityInContainer(target)
            || PrototypeOf(target) is not { } prototype
            || _whitelist.IsWhitelistPass(brain.HabitToolBlacklist, target)
            || (seen.Action == CrewletToolAction.Hand && InnateTouch(target)))
            return false;

        if (seen.Action is CrewletToolAction.Use or CrewletToolAction.Cast)
        {
            if (!Equipped(seen))
                return false;

            if (_mobStateQuery.HasComp(target))
            {
                if (!_humanoidQuery.HasComp(target))
                    return false;

                key = seen;
            }
            else
            {
                if (_whitelist.IsWhitelistPass(brain.TargetBlacklist, target))
                    return false;

                var group = GroupOf(brain.HabitGroups, target);
                key = seen with { Target = group == null ? (EntProtoId?) prototype : null, Group = group };
            }
        }
        else if (seen.Action == CrewletToolAction.Press)
        {
            if (seen.VerbType is not { } message
                || !brain.UiMessages.Contains(message)
                || _mobStateQuery.HasComp(target)
                || _whitelist.IsWhitelistPass(brain.TargetBlacklist, target))
                return false;

            var group = GroupOf(brain.HabitGroups, target);
            key = seen with { Target = group == null ? (EntProtoId?) prototype : null, Group = group };
        }
        else if (seen.Action == CrewletToolAction.Verb)
        {
            if (seen.VerbType is not { } verbType || !brain.VerbTypes.Contains(verbType))
                return false;

            var mob = _mobStateQuery.HasComp(target);
            if (!mob && _whitelist.IsWhitelistPass(brain.TargetBlacklist, target))
                return false;

            var person = mob && _humanoidQuery.HasComp(target);
            key = seen with { Target = person ? null : (EntProtoId?) prototype, Group = null };
        }
        else if (_mobStateQuery.HasComp(target))
        {
            if (seen.Action != CrewletToolAction.Hand)
                return false;

            key = seen with { Target = _humanoidQuery.HasComp(target) ? null : (EntProtoId?) prototype };
        }
        else
        {
            if (seen.Action == CrewletToolAction.Hand && _itemQuery.HasComp(target))
                return false;

            if (_vendingQuery.HasComp(target))
            {
                key = new CrewletHabitKey(CrewletToolAction.Vend, null, null, null, null, null, null, null);
            }
            else if (_whitelist.IsWhitelistPass(brain.InterfaceTargets, target)
                || _whitelist.IsWhitelistPass(brain.TargetBlacklist, target)
                || _whitelist.IsWhitelistPass(brain.ActivateBlacklist, target))
            {
                return false;
            }
            else
            {
                var group = GroupOf(brain.HabitGroups, target);
                var shape = group == null ? (EntProtoId?) prototype : null;
                key = new CrewletHabitKey(seen.Action, null, shape, null, null, group, null, null);
            }
        }

        return true;
    }

    private string? GroupOf(Dictionary<string, EntityWhitelist> groups, EntityUid uid)
    {
        foreach (var (group, whitelist) in groups)
        {
            if (_whitelist.IsWhitelistPass(whitelist, uid))
                return group;
        }

        return null;
    }

    private bool HabitFits(Entity<CrewletBrainComponent> ent, CrewletHabit habit, EntityUid uid)
    {
        var key = habit.Key;
        var shaped = key.Action switch
        {
            CrewletToolAction.Vend => _vendingQuery.HasComp(uid),
            CrewletToolAction.Floor => false,
            _ when key.Group != null => GroupOf(ent.Comp.HabitGroups, uid) == key.Group,
            CrewletToolAction.Use or CrewletToolAction.Verb or CrewletToolAction.Cast or CrewletToolAction.Hand
                when key.Target == null => _humanoidQuery.HasComp(uid),
            _ => PrototypeOf(uid) == key.Target,
        };

        var action = key.Action == CrewletToolAction.Vend ? CrewletToolAction.Activate : key.Action;
        var ignored = uid == ent.Comp.KnownOwner ? habit.Varied | BondFacts : habit.Varied;
        return shaped
            && ((Facts(ent, uid) ^ habit.Facts) & ~ignored) == CrewletFacts.None
            && TryHabitKey(ent, key with { Action = action }, uid, out var found)
            && found == key
            && HabitUsable(ent, key, uid);
    }

    private bool HabitUsable(Entity<CrewletBrainComponent> ent, CrewletHabitKey key, EntityUid uid)
    {
        return key.Action switch
        {
            CrewletToolAction.Vend => CanVend(uid) && Authorized(ent, uid),
            CrewletToolAction.Activate or CrewletToolAction.Hand => _mobStateQuery.HasComp(uid) || Authorized(ent, uid),
            CrewletToolAction.Press => ent.Comp.Presses.ContainsKey(key) && Authorized(ent, uid),
            CrewletToolAction.Verb => Tooled(key)
                || (FindVerb(ent, uid, key, true) is { } verb && (!verb.Disabled || _mobStateQuery.HasComp(uid))),
            CrewletToolAction.Cast => key.Ability is { } ability && CastReady(ent.Comp, ability),
            _ => true,
        };
    }

    private static bool Tooled(CrewletHabitKey key)
    {
        return key.Tool != null || key.ToolGroup != null;
    }

    private static bool Equipped(CrewletHabitKey key)
    {
        return Tooled(key) || key.Ability != null;
    }

    private static bool Chore(CrewletHabitKey key)
    {
        return key.Action == CrewletToolAction.Activate
            || (key.Action == CrewletToolAction.Hand && (key.Target != null || key.Group != null));
    }

    private CrewletFacts Facts(Entity<CrewletBrainComponent> ent, EntityUid uid)
    {
        if (!_mobStateQuery.TryComp(uid, out var mobState))
            return CrewletFacts.None;

        var facts = CrewletFacts.None;
        if (_mobState.IsCritical(uid, mobState))
            facts |= CrewletFacts.Critical;

        if (_mobState.IsDead(uid, mobState))
            facts |= CrewletFacts.Dead;

        if (!_actionBlocker.CanInteract(uid, null))
            facts |= CrewletFacts.Helpless;

        if (TryComp<CuffableComponent>(uid, out var cuffable) && _cuffable.IsCuffed((uid, cuffable)))
            facts |= CrewletFacts.Cuffed;

        if (_buckle.IsBuckled(uid))
            facts |= CrewletFacts.Buckled;

        if (uid == ent.Comp.KnownOwner)
            facts |= CrewletFacts.Owner;

        if (!TryComp<CrewletReputationComponent>(ent, out var reputation))
            return facts;

        var opinion = _reputation.GetOpinion((ent.Owner, reputation), uid);
        if (opinion >= reputation.FriendlyThreshold)
            facts |= CrewletFacts.Liked;
        else if (opinion <= reputation.WaryThreshold)
            facts |= CrewletFacts.Disliked;

        return facts;
    }

    private bool RunVerb(Entity<CrewletBrainComponent> ent, EntityUid target, CrewletHabitKey key)
    {
        if (FindVerb(ent, target, key, false) is not { Disabled: false } verb)
            return false;

        _verbs.ExecuteVerb(verb, ent, target);
        return true;
    }

    private Verb? FindVerb(Entity<CrewletBrainComponent> ent, EntityUid target, CrewletHabitKey key, bool force)
    {
        if (Verb.VerbTypes.FirstOrDefault(type => type.Name == key.VerbType) is not { } verbType)
            return null;

        foreach (var verb in _verbs.GetLocalVerbs(target, ent, verbType, force))
        {
            if (VerbName(verb) == key.Verb)
                return verb;
        }

        return null;
    }

    private static string VerbName(Verb verb)
    {
        return $"{verb.Category?.Text} {verb.Text}".Trim();
    }

    private bool CanVend(EntityUid uid)
    {
        if (!_vendingQuery.TryComp(uid, out var machine)
            || machine.Broken
            || machine.Ejecting
            || !_power.IsPowered(uid))
            return false;

        return Stocked(machine.Inventory) || (machine.Contraband && Stocked(machine.ContrabandInventory));
    }

    private bool Authorized(EntityUid crewlet, EntityUid machine)
    {
        if (!TryComp<AccessReaderComponent>(machine, out var reader) || HasComp<EmaggedComponent>(machine))
            return true;

        var items = _accessReader.FindPotentialAccessItems(crewlet);
        var access = _accessReader.FindAccessTags(crewlet, items);
        _accessReader.FindStationRecordKeys(crewlet, out var keys, items);
        return _accessReader.IsAllowed(access, keys, machine, reader);
    }

    private static bool Stocked(Dictionary<string, VendingMachineInventoryEntry> inventory)
    {
        foreach (var entry in inventory.Values)
        {
            if (entry.Amount > 0)
                return true;
        }

        return false;
    }

    private bool Vend(Entity<CrewletBrainComponent> ent, EntityUid machine)
    {
        if (!CanVend(machine)
            || !_interaction.InRangeAndAccessible(ent.Owner, machine)
            || !_actionBlocker.CanInteract(ent, machine)
            || !_vending.IsAuthorized(machine, ent))
            return false;

        _vending.EjectRandom(machine, false);
        return true;
    }

    private bool Press(Entity<CrewletBrainComponent> ent, EntityUid machine, CrewletHabitKey key)
    {
        if (!ent.Comp.Presses.TryGetValue(key, out var press))
            return false;

        if (!_ui.IsUiOpen(machine, press.UiKey, ent.Owner))
            _interaction.InteractionActivate(ent, machine);

        if (!_ui.IsUiOpen(machine, press.UiKey, ent.Owner))
            return false;

        press.Actor = ent.Owner;
        _ui.RaiseUiMessage(machine, press.UiKey, press);
        _ui.CloseUi(machine, press.UiKey, ent.Owner);
        return true;
    }

    private void UpdateWatches(Entity<CrewletBrainComponent> ent, TimeSpan now)
    {
        var watches = ent.Comp.Watches;
        for (var i = watches.Count - 1; i >= 0; i--)
        {
            var watch = watches[i];
            if (Advance(ent.Comp, ref watch, now))
                watches[i] = watch;
            else
                watches.RemoveAt(i);
        }
    }

    private bool Advance(CrewletBrainComponent brain, ref CrewletWatch watch, TimeSpan now)
    {
        switch (watch.State)
        {
            case CrewletWatchState.Seen:
                if (StartedDoAfter(watch) is { } id)
                {
                    watch.State = CrewletWatchState.DoAfter;
                    watch.DoAfter = id;
                    return true;
                }

                if (now < watch.Seen + DoAfterGrace)
                    return true;

                watch.State = CrewletWatchState.Settle;
                watch.CheckAt = watch.Seen + brain.HabitSettleTime;
                return Sent(watch) && (watch.Handled || watch.Expendable);
            case CrewletWatchState.DoAfter:
                if (OwnerDoAfter(watch.Owner, watch.DoAfter) is not { } doAfter
                    || doAfter.Cancelled
                    || now - watch.Seen > brain.HabitWatchTime)
                    return false;

                if (doAfter.Completed)
                {
                    watch.State = CrewletWatchState.Settle;
                    watch.CheckAt = now + brain.HabitSettleTime;
                    if (Released(watch))
                        watch.Form = null;
                }

                return true;
            case CrewletWatchState.Settle:
                if (now < watch.CheckAt)
                    return true;

                Tally(brain, watch);
                watch.State = CrewletWatchState.Counted;
                watch.CheckAt = now + brain.HabitWatchTime;
                return !watch.Expendable;
            default:
                return now < watch.CheckAt;
        }
    }

    private DoAfter? OwnerDoAfter(EntityUid owner, ushort index)
    {
        if (!TryComp<DoAfterComponent>(owner, out var doAfters))
            return null;

        foreach (var (id, doAfter) in doAfters.DoAfters)
        {
            if (id == index)
                return doAfter;
        }

        return null;
    }

    private ushort? StartedDoAfter(CrewletWatch watch)
    {
        if (!TryComp<DoAfterComponent>(watch.Owner, out var doAfters))
            return null;

        foreach (var (id, doAfter) in doAfters.DoAfters)
        {
            if (!doAfter.Cancelled
                && !doAfter.Completed
                && doAfter.StartTime >= watch.Seen
                && (doAfter.Args.Target == watch.Target || doAfter.Args.EventTarget == watch.Target))
                return id;
        }

        return null;
    }

    private void Tally(CrewletBrainComponent brain, CrewletWatch watch)
    {
        var key = watch.Key;
        var habits = brain.Habits;
        var index = IndexOf(habits, key);
        if (index >= 0)
        {
            var habit = habits[index];
            habit.Count++;
            habit.Varied |= habit.Facts ^ watch.Facts;
            habit.ToolState = Common(habit.ToolState, watch.ToolState);
            habit.Form = habit.Form == null ? null : watch.Form;
            habits[index] = habit;
        }
        else
        {
            habits.Add(new CrewletHabit(key,
                1,
                false,
                watch.Risky,
                watch.Facts,
                CrewletFacts.None,
                watch.ToolState,
                watch.Form,
                null));
            Trim(brain);
        }

        if (watch.Press is { } press)
            brain.Presses[key] = press;

        if (brain.OwnerLine is { } line && (watch.Seen - brain.OwnerLineAt).Duration() <= brain.PhraseWindow)
            Bind(brain, key, line);

        Link(brain, watch);
        Rebalance(brain);
    }

    private static void Bind(CrewletBrainComponent brain, CrewletHabitKey key, string line)
    {
        var index = IndexOf(brain.Habits, key);
        if (index >= 0)
            brain.Habits[index] = brain.Habits[index] with { Phrase = line };
    }

    private void Untrain(Entity<CrewletBrainComponent> ent)
    {
        var brain = ent.Comp;
        if (brain.LastHabit is not { } key || _timing.CurTime >= brain.UntrainUntil)
            return;

        brain.LastHabit = null;
        var index = IndexOf(brain.Habits, key);
        if (index < 0)
            return;

        brain.Habits.RemoveAt(index);
        brain.Presses.Remove(key);
        Forget(brain, key);
        Rebalance(brain);
        _chat.TryEmoteWithChat(ent, brain.UntrainEmote, forceEmote: true);
    }

    private static int IndexOf(List<CrewletHabit> habits, CrewletHabitKey key)
    {
        for (var i = 0; i < habits.Count; i++)
        {
            if (habits[i].Key == key)
                return i;
        }

        return -1;
    }

    private static void Trim(CrewletBrainComponent brain)
    {
        var habits = brain.Habits;
        var candidates = 0;
        var weakest = -1;
        for (var i = 0; i < habits.Count - 1; i++)
        {
            if (habits[i].Learned)
                continue;

            candidates++;
            if (weakest < 0 || habits[i].Count < habits[weakest].Count)
                weakest = i;
        }

        if (candidates < brain.MaxCandidates || weakest < 0)
            return;

        brain.Presses.Remove(habits[weakest].Key);
        habits.RemoveAt(weakest);
    }

    private static void Rebalance(CrewletBrainComponent brain)
    {
        var habits = brain.Habits;
        while (true)
        {
            var best = -1;
            var weakest = -1;
            var learned = 0;
            for (var i = 0; i < habits.Count; i++)
            {
                var habit = habits[i];
                if (habit.Learned)
                {
                    learned++;
                    if (weakest < 0 || habit.Count < habits[weakest].Count)
                        weakest = i;
                }
                else if (habit.Count >= LearnThreshold(brain, habit)
                    && (best < 0 || habit.Count > habits[best].Count))
                {
                    best = i;
                }
            }

            if (best < 0)
                return;

            if (learned >= brain.MaxHabits)
            {
                if (weakest < 0 || habits[best].Count <= habits[weakest].Count)
                    return;

                habits[weakest] = habits[weakest] with { Learned = false };
            }

            habits[best] = habits[best] with { Learned = true };
        }
    }

    private static int LearnThreshold(CrewletBrainComponent brain, CrewletHabit habit)
    {
        if (habit.Risky)
            return brain.RiskyLearnAfter;

        return Chore(habit.Key) ? brain.ChoreLearnAfter : brain.LearnAfter;
    }

    private EntProtoId? PrototypeOf(EntityUid uid)
    {
        if (!TryComp(uid, out MetaDataComponent? meta) || meta.EntityPrototype is not { } prototype)
            return null;

        return new EntProtoId(prototype.ID);
    }
}
