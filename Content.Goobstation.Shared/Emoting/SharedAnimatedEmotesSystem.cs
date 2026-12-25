// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Goobstation.Maths.FixedPoint;
using Content.Goobstation.Shared.Projectiles;
using Content.Shared.Chat;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Emoting;
using Content.Shared.Hands.Components;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Silicons.Borgs.Components;
using Content.Shared.Standing;
using Content.Shared.Stunnable;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Goobstation.Shared.Emoting;

public abstract class SharedAnimatedEmotesSystem : EntitySystem
{
    // todo marty this is dogshit
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IPrototypeManager _prototypeManager = default!; // Omu
    [Dependency] private readonly DamageableSystem _damageable = default!; // Omu

    private const float DodgeStaminaCost = 20f;
    private const float BorgDodgeBatteryCost = 20f;
    private const string FlipDodgeEffect = "EffectParry";

    // Omustation
    private const int SixsevenDamage = 670;
    private const string SixsevenDamageType = "Cellular"; // genetic
    // end Omustation

    public static readonly TimeSpan FlipDuration = TimeSpan.FromMilliseconds(500);

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AnimatedEmotesComponent, ComponentGetState>(OnGetState);
        SubscribeLocalEvent<AnimatedEmotesComponent, BeforeEmoteEvent>(OnBeforeEmote);
    }

    private void OnGetState(Entity<AnimatedEmotesComponent> ent, ref ComponentGetState args)
    {
        args.State = new AnimatedEmotesComponentState(ent.Comp.Emote);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<PendingAnimatedEmoteComponent>();
        while (query.MoveNext(out var uid, out var pending))
        {
            if (now < pending.ExpireTime)
                continue;

            RemCompDeferred<PendingAnimatedEmoteComponent>(uid);
        }
    }

    private void OnBeforeEmote(Entity<AnimatedEmotesComponent> ent, ref BeforeEmoteEvent args)
    {
        // begin Omu
        if (args.Emote.ID == "Sixseven"
            && !(TryComp<HandsComponent>(ent.Owner, out var hands) && hands.Count > 1))
        {
            args.Cancel();
            return;
        }
        // end Omu

        if (args.Emote.ID != "Flip") // todo pending emote for other anims.
            return;
        var uid = ent.Owner;

        if (HasComp<BorgChassisComponent>(uid)
            && TryComp<MobStateComponent>(uid, out var state))
        {
            if (state.CurrentState != MobState.Alive)
            {
                args.Cancel();
                return;
            }

            var pendingBorg = EnsureComp<PendingAnimatedEmoteComponent>(uid);
            pendingBorg.ExpireTime = _timing.CurTime + FlipDuration;
            Dirty(uid, pendingBorg);
            return;
        }

        if (!TryComp<StandingStateComponent>(uid, out var standing))
        {
            args.Cancel();
            return;
        }

        if (HasComp<PendingAnimatedEmoteComponent>(uid))
            return;

        if (!standing.Standing
            || HasComp<KnockedDownComponent>(uid)
            || HasComp<StunnedComponent>(uid))
        {
            args.Cancel();
            return;
        }

        var newPending = EnsureComp<PendingAnimatedEmoteComponent>(uid);
        newPending.ExpireTime = _timing.CurTime + FlipDuration;
        Dirty(uid, newPending);
    }
/* Omu No
    public void ApplyFlipEffects(EntityUid uid)
    {
        if (!TryComp<PendingAnimatedEmoteComponent>(uid, out var pending))
            return;

        var immunity = EnsureComp<ProjectileImmunityComponent>(uid);
        immunity.ExpireTime = pending.ExpireTime;
        immunity.DodgeEffect = FlipDodgeEffect;

        if (HasComp<BorgChassisComponent>(uid))
            immunity.BatteryCostPerDodge = BorgDodgeBatteryCost;
        else
            immunity.StaminaCostPerDodge = DodgeStaminaCost;

        Dirty(uid, immunity);
    }
    */

    // begin Omustation
    public void ApplySixsevenEffects(EntityUid uid)
    {
        if (!TryComp<DamageableComponent>(uid, out var damageableComponent))
            return;

        DamageSpecifier damage = new DamageSpecifier(_prototypeManager.Index<DamageTypePrototype>(SixsevenDamageType), FixedPoint2.FromHundredths(SixsevenDamage));

        _damageable.TryChangeDamage(uid, damage);

    }
    // End omustation
}
