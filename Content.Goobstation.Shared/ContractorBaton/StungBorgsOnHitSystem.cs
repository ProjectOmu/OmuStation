// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Shared.Item.ItemToggle;
using Content.Shared.Jittering;
using Content.Shared.Projectiles;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Melee.Events;

namespace Content.Goobstation.Shared.ContractorBaton;

public sealed class StungBorgsOnHitSystem : EntitySystem
{
    [Dependency] private readonly ItemToggleSystem _toggle = default!;
    [Dependency] private readonly SharedStunSystem _stun = default!;
    [Dependency] private readonly SharedJitteringSystem _jitter = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StunBorgsOnHitComponent, MeleeHitEvent>(OnHit);
        SubscribeLocalEvent<StunBorgsOnHitComponent, ProjectileHitEvent>(OnProjectileHit); // Omu
    }

    private void OnHit(Entity<StunBorgsOnHitComponent> ent, ref MeleeHitEvent args)
    {
        if (!_toggle.IsActivated(ent.Owner))
            return;

        foreach (var borg in args.HitEntities.Where(HasComp<BorgChassisComponent>))
        {
            _stun.TryUpdateParalyzeDuration(borg, ent.Comp.ParalyzeDuration);
            _jitter.DoJitter(borg, ent.Comp.ParalyzeDuration, true);
        }
    }
    private void OnProjectileHit(Entity<StunBorgsOnHitComponent> ent, ref ProjectileHitEvent args) // Omu start
    {
        if (!HasComp<BorgChassisComponent>(args.Target))
            return;
        _stun.TryUpdateParalyzeDuration(args.Target, ent.Comp.ParalyzeDuration);
        _jitter.DoJitter(args.Target, ent.Comp.ParalyzeDuration, true);
    } // Omu end
}

