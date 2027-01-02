using System.Numerics;
using Content.Shared.Projectiles;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Map;
using Robust.Shared.Physics.Events;
using Robust.Shared.Timing;
using Content.Shared.Damage.Systems;

namespace Content.Goobstation.Shared.Projectiles;

public sealed partial class ProjectileImmunitySystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ProjectileImmunityComponent, PreventCollideEvent>(OnPreventCollide);
        SubscribeLocalEvent<ProjectileImmunityComponent, ProjectileReflectAttemptEvent>(OnProjectileReflect);
        SubscribeLocalEvent<ProjectileImmunityComponent, HitScanReflectAttemptEvent>(OnHitscanReflect);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<ProjectileImmunityComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.ExpireTime != null && now >= comp.ExpireTime)
                RemCompDeferred<ProjectileImmunityComponent>(uid);
        }
    }

    private void OnPreventCollide(Entity<ProjectileImmunityComponent> ent, ref PreventCollideEvent args)
    {
        if (!HasComp<ProjectileComponent>(args.OtherEntity))
            return;

        if (!args.OtherFixture.Hard)
            return;

        args.Cancelled = true;

        if (_timing.IsFirstTimePredicted)
            TrySpawnDodgeEffect(ent, args.OtherEntity);
    }

    private void OnProjectileReflect(Entity<ProjectileImmunityComponent> ent, ref ProjectileReflectAttemptEvent args)
    {
        args.Cancelled = true;

        if (_timing.IsFirstTimePredicted)
            TrySpawnDodgeEffect(ent, args.ProjUid);
    }

    private void OnHitscanReflect(Entity<ProjectileImmunityComponent> ent, ref HitScanReflectAttemptEvent args)
    {
        if (args.Reflected)
            return;

        args.Reflected = true;

        if (ent.Comp.DodgeEffect != null)
            PredictedSpawnAttachedTo(ent.Comp.DodgeEffect.Value, new EntityCoordinates(ent, Vector2.Zero)); // Trauma - predicted
    }

    private void TrySpawnDodgeEffect(Entity<ProjectileImmunityComponent> ent, EntityUid projectile)
    {
        if (ent.Comp.DodgeEffect == null)
            return;

        if (TerminatingOrDeleted(projectile))
            return;

        if (!ent.Comp.DodgedEntities.Add(projectile))
            return;

	// omu we never got this or some shit. Fuck my chud life.
	// if (ent.Comp.StaminaCostPerDodge > 0)
        //    _stamina.TakeStaminaDamage(ent, ent.Comp.StaminaCostPerDodge, logDamage: false, ignoreResist: true);

        if (ent.Comp.DodgeEffect != null)
            PredictedSpawnAttachedTo(ent.Comp.DodgeEffect.Value, new EntityCoordinates(ent, Vector2.Zero)); // Trauma - predicted
    }
}
