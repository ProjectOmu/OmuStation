using System.Diagnostics.CodeAnalysis;
using Content.Goobstation.Shared.Body;
using Content.Server._Impstation.Thaven.Components;
using Content.Server.Body.Components;
using Content.Server.Body.Systems;
using Content.Shared.Atmos;
using Content.Shared.Body.Components;
using Content.Shared.Body.Organ;
using Content.Shared.Drunk;
using Content.Shared.Mobs.Systems;
using Content.Shared.Atmos.Components;
using Content.Shared.Body.Systems;

namespace Content.Server._Impstation.Thaven.Systems;

/// <summary>
/// Handles breathing for any entity that has Thaven lungs installed.
/// The organ (ThavenBreatherComponent) is the source of all configuration.
/// Events are intercepted at the body level before RespiratorSystem processes them.
/// </summary>
public sealed class ThavenBreatherSystem : EntitySystem
{
    [Dependency] private readonly BodySystem _body = default!;
    [Dependency] private readonly RespiratorSystem _respirator = default!;
    [Dependency] private readonly SharedDrunkSystem _drunk = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;

    private const float MinIntoxicatingGasMoles = 0.01f;

    public override void Initialize()
    {
        base.Initialize();
        var before = new[] { typeof(RespiratorSystem) };
        SubscribeLocalEvent<RespiratorComponent, CanMetabolizeGasEvent>(OnCanMetabolizeGas, before: before);
        SubscribeLocalEvent<RespiratorComponent, InhaledGasEvent>(OnInhaledGas, before: before);
        SubscribeLocalEvent<RespiratorComponent, CheckNeedsAirEvent>(OnCheckNeedsAir, before: before);
    }

    private void OnCanMetabolizeGas(Entity<RespiratorComponent> ent, ref CanMetabolizeGasEvent args)
    {
        if (!TryGetActiveThavenLung(ent, out var lung))
            return;

        args.Handled = true;
        args.Toxic = false;
        args.Saturation = args.Gas.Pressure >= lung.Comp1.MinPressure
            ? lung.Comp1.SaturationPerBreath
            : 0f;
    }

    private void OnInhaledGas(Entity<RespiratorComponent> ent, ref InhaledGasEvent args)
    {
        if (!TryGetActiveThavenLung(ent, out var lung))
            return;

        if (!TryComp<BodyComponent>(ent, out var body))
            return;

        // Always handle so normal lung gas chemistry does not run.
        args.Handled = true;

        // Thaven respiration depends on pressure and breathing motion, not pulmonary gas storage.
        var discardedGas = new GasMixture(args.Gas.Volume);
        _respirator.RemoveGasFromBody((ent.Owner, body), discardedGas);

        var hasBreathPressure = args.Gas.Pressure >= lung.Comp1.MinPressure;
        if (hasBreathPressure)
        {
            _respirator.UpdateSaturation(ent.Owner, lung.Comp1.SaturationPerBreath, ent.Comp);
            args.Succeeded = true;
        }

        // Use the gas mixture that was actually inhaled so internals, masks, and
        // other redirected breathing sources still apply Frezon intoxication.
        var totalMoles = args.Gas.TotalMoles;
        if (totalMoles <= 0f)
            return;

        var intoxicatingGasMoles = args.Gas.GetMoles(lung.Comp1.IntoxicatingGas);
        var intoxicatingGasRatio = intoxicatingGasMoles / totalMoles;

        if (intoxicatingGasMoles < MinIntoxicatingGasMoles)
            return;

        if (intoxicatingGasRatio < lung.Comp1.IntoxicatingGasMinRatio)
            return;

        var drunkenness = Math.Max(
            intoxicatingGasRatio * lung.Comp1.IntoxicatingGasDurationScale,
            lung.Comp1.IntoxicatingGasMinDuration);

        if (lung.Comp1.IntoxicatingGasMaxDuration > 0f)
            drunkenness = Math.Min(drunkenness, lung.Comp1.IntoxicatingGasMaxDuration);

        _drunk.TryApplyDrunkenness(ent.Owner, TimeSpan.FromSeconds(drunkenness)); // Guessing its seconds here but i have no clue -- upstreamer
    }

    private void OnCheckNeedsAir(Entity<RespiratorComponent> ent, ref CheckNeedsAirEvent args)
    {
        if (!TryGetActiveThavenLung(ent, out var lung))
            return;

        // when in crit, thavens should take respiratory damage like everyone else.
        // skipping this check means adequate air pressure would keep them alive forever.
        if (_mobState.IsIncapacitated(ent.Owner))
        {
            _respirator.UpdateSaturation(ent.Owner, -lung.Comp1.SaturationPerBreath, skipNeedsAirCheck: true);
            return;
        }
        //Hideko: incorporates the new breathing check
        if (CanBreatheCurrentAir(ent, lung.Comp1))
        {
            args.Cancelled = true;
            return;
        }
        // No adequate atmosphere - drain saturation so normal suffocation kicks in.
        // Skip the needs-air check to avoid recursively re-raising the same event.
        _respirator.UpdateSaturation(ent.Owner, -lung.Comp1.SaturationPerBreath, skipNeedsAirCheck: true);
    }
    // Hideko: So now instead of taking an real ass gulp of air from the tank just to check if the air is breathable it now creates clone and then takes a gulp from
    // that one to check if the air is breathable.
    private bool CanBreatheCurrentAir(Entity<RespiratorComponent> ent, ThavenBreatherComponent lung)
    {
        if (TryComp<InternalsComponent>(ent, out var internals))
        {
            if (internals.GasTankEntity == null)
            {
                return _respirator.CanMetabolizeInhaledAir((ent.Owner, ent.Comp));
            }
            var tank = Comp<GasTankComponent>(internals.GasTankEntity.Value);
            var preview = tank.Air.Clone();
            var molesToTake = tank.OutputPressure * ent.Comp.BreathVolume
                            / (Atmospherics.R * preview.Temperature);

            preview = preview.Remove(molesToTake);
            preview.Volume = ent.Comp.BreathVolume;

            return _respirator.CanMetabolizeInhaledAir((ent.Owner, ent.Comp), preview);
        }
        else
        {
            return _respirator.CanMetabolizeInhaledAir((ent.Owner, ent.Comp));
        }
    }
    private bool TryGetActiveThavenLung(
        EntityUid uid,
        [NotNullWhen(true)] out Entity<ThavenBreatherComponent, OrganComponent> lung)
    {
        lung = default;

        if (!TryComp<BodyComponent>(uid, out var body))
            return false;

        if (!_body.TryGetBodyOrganEntityComps<ThavenBreatherComponent>((uid, body), out var lungs))
            return false;

        foreach (var organ in lungs)
        {
            if (!organ.Comp2.Enabled)
                continue;

            lung = organ;
            return true;
        }

        return false;
    }
}
