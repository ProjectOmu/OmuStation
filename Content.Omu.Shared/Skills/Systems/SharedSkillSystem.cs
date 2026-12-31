// SPDX-License-Identifier: MIT

using System.Linq;
using Content.Omu.Common.DoAfter;
using Content.Omu.Shared.Skills.Components;
using Content.Shared._DV.Weapons.Ranged.Systems;
using Content.Shared._Omu.Skills;
using Content.Shared.Examine;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mind;
using Content.Shared.Popups;
using Content.Shared.Weapons.Ranged.Events;
using Content.Shared.Wieldable;
using Robust.Shared.Prototypes;

namespace Content.Omu.Shared.Skills.Systems;

public abstract class SharedSkillSystem : EntitySystem
{
    [Dependency] protected readonly IPrototypeManager PrototypeManager = default!;
    [Dependency] protected readonly SharedMindSystem MindSystem = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SkillRequirementComponent, DoAfterUsedDelayEvent>(OnUsedDelay);
        SubscribeLocalEvent<SkillRequirementComponent, ExaminedEvent>(OnRequirementExamined);
        SubscribeLocalEvent<SkillRequirementComponent, ShotAttemptedEvent>(CheckGunHardRequirments);
        SubscribeLocalEvent<SkillSpreadComponent, GunRefreshModifiersEvent>(OnGunRefreshModifiersSpread, after: new[] { typeof(SharedWieldableSystem), typeof(GunAccuracyModifierSystem) });
        SubscribeLocalEvent<SkillRecoilComponent, GunRefreshModifiersEvent>(OnGunRefreshModifiersRecoil, after: new[] { typeof(SharedWieldableSystem), typeof(GunAccuracyModifierSystem) });
    }

    private void OnUsedDelay(Entity<SkillRequirementComponent> ent, ref DoAfterUsedDelayEvent args)
    {
        if (!_hands.IsHolding(args.User, ent.Owner) || !MindSystem.TryGetMind(args.User, out var mind, out _))
            return;

        if (ent.Comp.RequiredSkill is { } required && GetLevel(mind, [required]) < ent.Comp.RequiredLevel)
        {
            args.Cancelled = true;
            _popup.PopupEntity(Loc.GetString("skill-requirment-unmet"), args.User, args.User, PopupType.SmallCaution);
            return;
        }

        args.Multiplier /= GetSpeed(args.User, mind, ent.Comp);
    }

    private void OnRequirementExamined(Entity<SkillRequirementComponent> ent, ref ExaminedEvent args)
    {
        if (!MindSystem.TryGetMind(args.Examiner, out var mind, out _))
            return;
        //Check for hard skill requriments and print out what skill is needed
        if (ent.Comp.RequiredSkill is { } required && PrototypeManager.TryIndex(required, out var skill))
        {
            args.PushMarkup(Loc.GetString("skill-requirement-examine-required",
                ("skill", Loc.GetString(skill.Name)),
                ("level", ent.Comp.RequiredLevel)));
        }
        //Print with what skills this weapon/tool scales
        foreach (var skillid in ent.Comp.Skills)
        {
            if (!PrototypeManager.TryIndex(skillid, out var skill_)) continue;
            args.PushMarkup(Loc.GetString("skill-requirement-scaling-skill",
                ("skill", Loc.GetString(skill_.Name))));
        }
        //Print what skill level results in a speed of 1
        if (TryFindReferenceSkillLevel(ent.Comp.Modifiers, out var referenceLevel))
        {
            args.PushMarkup(Loc.GetString("skill-requirement-reference-level",
                ("level", referenceLevel)));
        }
        //Hide the effective speed if this is true
        if (!ent.Comp.HideExamine)
        {
            args.PushMarkup(Loc.GetString("skill-requirement-examine-speed",
                ("speed", Math.Round(GetSpeed(args.Examiner, mind, ent.Comp), 2))));
        }

    }

    private void OnGunRefreshModifiersSpread(Entity<SkillSpreadComponent> ent, ref GunRefreshModifiersEvent args)
    {
        if (args.Gun.Comp.Holder is not { } holder || !MindSystem.TryGetMind(holder, out var mind, out _))
            return;

        if (!HasComp<SkillHolderComponent>(mind))
            return; // If they don't have skill holder, don't take it into account; Awebo
        var commandMod = (GetCommandBonus(holder, mind) - 1) * 0.5 + 1;
        var spread = GetModifier(ent.Comp.Modifiers, GetLevel(mind, ent.Comp.Skills))
            / commandMod;
        //args.MinAngle *= spread; we dont edit min angle
        if (args.MaxAngle * spread > args.MinAngle)
        {
            args.MaxAngle *= spread;
        }
        else
        {
            args.MaxAngle /= args.MaxAngle;//set to one then make equal to min angle
            args.MaxAngle *= args.MinAngle;
        }
    }
    private void OnGunRefreshModifiersRecoil(Entity<SkillRecoilComponent> ent, ref GunRefreshModifiersEvent args)
    {
        if (args.Gun.Comp.Holder is not { } holder || !MindSystem.TryGetMind(holder, out var mind, out _))
            return;

        if (!HasComp<SkillHolderComponent>(mind))
            return; // If they don't have skill holder, don't take it into account; Awebo
        var commandMod = (GetCommandBonus(holder, mind) - 1) * 0.5 + 1;
        var recoil = GetModifier(ent.Comp.Modifiers, GetLevel(mind, ent.Comp.Skills))
            / commandMod;

        args.AngleIncrease *= recoil;
    }
    private void CheckGunHardRequirments(Entity<SkillRequirementComponent> ent, ref ShotAttemptedEvent args)
    {
        if (!_hands.IsHolding(args.User, ent.Owner) || !MindSystem.TryGetMind(args.User, out var mind, out _))
            return;

        if (ent.Comp.RequiredSkill is { } required && GetLevel(mind, [required]) < ent.Comp.RequiredLevel)
        {
            args.Cancel();
            _popup.PopupEntity(Loc.GetString("skill-requirment-unmet"), args.User, args.User, PopupType.SmallCaution);
            return;
        }
    }

    private float GetSpeed(EntityUid user, EntityUid mind, SkillRequirementComponent requirement)
    {
        return GetModifier(requirement.Modifiers, GetLevel(mind, requirement.Skills))
            * GetCommandBonus(user, mind);
    }

    protected int GetLevel(EntityUid mind, IEnumerable<ProtoId<SkillPrototype>> skills)
    {
        if (!TryComp<SkillHolderComponent>(mind, out var holder))
            return 0;

        var level = int.MinValue;
        foreach (var skill in skills)
        {
            level = Math.Max(level, holder.Skills.GetValueOrDefault(skill));
        }

        return level == int.MinValue ? 0 : level;
    }

    protected static float GetModifier(SortedDictionary<int, float> modifiers, int level)
    {
        if (modifiers.Count == 0)
            return 1f;

        var modifier = modifiers.Values.First();
        foreach (var (threshold, value) in modifiers)
        {
            if (threshold > level)
                break;

            modifier = value;
        }

        return modifier;
    }

    protected float GetCommandBonus(EntityUid user, EntityUid mind)
    {
        if (!TryComp<SkillHolderComponent>(mind, out var holder) || holder.Departments.Count == 0)
            return 1f;

        var coordinates = Transform(user).Coordinates;
        var bonus = 1f;
        using var query = EntityQueryEnumerator<SkillCommandComponent, TransformComponent>();
        while (query.MoveNext(out var commandUid, out var command, out var xform))
        {
            if (command.Multiplier > bonus
                && command.Departments.Overlaps(holder.Departments)
                && _transform.InRange(coordinates, xform.Coordinates, command.Range)
                && user != commandUid)
                bonus = command.Multiplier;
        }

        return bonus;
    }
    /// <summary>
    /// Function to get the reference skill level where the modifier is equal to 1, if none such level exists retuns false
    /// </summary>
    /// <param name="modifiers"></param>
    /// <param name="level"></param>
    /// <returns></returns>
    private bool TryFindReferenceSkillLevel(SortedDictionary<int, float> modifiers, out int level)
    {
        level = 0;
        foreach (var valuePair in modifiers)
        {
            if (valuePair.Value == 1)
            {
                level = valuePair.Key;
                return true;
            }
        }
        return false;
    }
}
