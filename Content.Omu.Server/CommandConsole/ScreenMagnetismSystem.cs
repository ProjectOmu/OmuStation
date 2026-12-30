// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using Content.Omu.Shared.CommandConsole;
using Content.Server.Salvage.Magnet;
using Content.Shared.Emp;
using Content.Shared.Gravity;
using Content.Shared.Radiation.Components;
using Content.Shared.Singularity.Components;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Omu.Server.CommandConsole;

// i love CRTs and everything that they entail, including needing to degauss them occasionally. here's how that works.
public sealed class ScreenMagnetismSystem : EntitySystem
{
    private static readonly SoundSpecifier DegaussSound =
        new SoundPathSpecifier("/Audio/_Omu/Effects/CommandConsole/monitor_degauss.ogg");

    private static readonly TimeSpan UpdateDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan WarmTime = TimeSpan.FromSeconds(30);

    private const float AmbientRate = 1f / 3600f;
    private const float WarmStrength = 0.35f;
    private const float EmpWarp = 0.6f;
    private const float GravityRange = 8f;
    private const float GravityRate = 0.01f;
    private const float MagnetRange = 6f;
    private const float MagnetRate = 0.01f;
    private const float SingularityRange = 4f;
    private const float SingularityRate = 0.015f;
    private const float RadiationRange = 6f;
    private const float RadiationRate = 0.002f;

    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    private readonly List<(MapCoordinates Where, float Range, float Rate)> _sources = new();
    private TimeSpan _nextUpdate;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ScreenMagnetismComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ScreenMagnetismComponent, ScreenDegaussMessage>(OnDegaussPressed);
        SubscribeLocalEvent<ScreenMagnetismComponent, EmpPulseEvent>(OnEmp);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_timing.CurTime < _nextUpdate)
            return;

        _nextUpdate = _timing.CurTime + UpdateDelay;
        var seconds = (float) UpdateDelay.TotalSeconds;
        FindSources();

        var query = EntityQueryEnumerator<ScreenMagnetismComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var screen, out var xform))
        {
            var gain = AmbientRate * seconds;
            var where = _transform.GetMapCoordinates(uid, xform);
            foreach (var source in _sources)
            {
                if (source.Where.MapId != where.MapId)
                    continue;

                var distance = (source.Where.Position - where.Position).Length();
                if (distance < source.Range)
                    gain += source.Rate * (1f - distance / source.Range) * seconds;
            }

            Magnetize((uid, screen), gain);
        }
    }

    private void FindSources()
    {
        _sources.Clear();

        var gravity = EntityQueryEnumerator<GravityGeneratorComponent>();
        while (gravity.MoveNext(out var uid, out var generator))
        {
            if (generator.GravityActive)
                _sources.Add((_transform.GetMapCoordinates(uid), GravityRange, GravityRate));
        }

        var magnets = EntityQueryEnumerator<SalvageMagnetComponent>();
        while (magnets.MoveNext(out var uid, out _))
        {
            _sources.Add((_transform.GetMapCoordinates(uid), MagnetRange, MagnetRate));
        }

        var singularities = EntityQueryEnumerator<SingularityComponent>();
        while (singularities.MoveNext(out var uid, out var singularity))
        {
            _sources.Add((_transform.GetMapCoordinates(uid),
                SingularityRange * (1 + singularity.Level),
                SingularityRate * singularity.Level));
        }

        var radiation = EntityQueryEnumerator<RadiationSourceComponent>();
        while (radiation.MoveNext(out var uid, out var source))
        {
            if (source.Enabled && source.Intensity > 0f)
                _sources.Add((_transform.GetMapCoordinates(uid), RadiationRange, RadiationRate * source.Intensity));
        }
    }

    private void Magnetize(Entity<ScreenMagnetismComponent> ent, float amount)
    {
        var warp = Math.Min(1f, ent.Comp.Warp + amount);
        if (MathHelper.CloseTo(warp, ent.Comp.Warp))
            return;

        ent.Comp.Warp = warp;
        Dirty(ent);
    }

    private void OnMapInit(Entity<ScreenMagnetismComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.Seed = _random.NextFloat();
        Dirty(ent);
    }

    private void OnDegaussPressed(Entity<ScreenMagnetismComponent> ent, ref ScreenDegaussMessage args)
    {
        var now = _timing.CurTime;
        var strength = now - ent.Comp.DegaussedAt < WarmTime ? WarmStrength : 1f;

        ent.Comp.Warp = 0f;
        ent.Comp.DegaussedAt = now;
        ent.Comp.DegaussStrength = strength;
        ent.Comp.Seed = _random.NextFloat();
        Dirty(ent);

        _audio.PlayPvs(DegaussSound, ent, AudioParams.Default.WithVolume(strength < 1f ? -9f : -3f));
    }

    private void OnEmp(Entity<ScreenMagnetismComponent> ent, ref EmpPulseEvent args)
    {
        Magnetize(ent, EmpWarp);
    }
}
