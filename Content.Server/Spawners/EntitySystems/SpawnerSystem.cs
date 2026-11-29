// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Threading;
using Content.Server.Spawners.Components;
using Robust.Shared.Random;
using Content.Shared.Friends.Components; // Shitmed Change
using Content.Shared._Shitmed.Spawners.EntitySystems; // Shitmed Change

namespace Content.Server.Spawners.EntitySystems;

public sealed class SpawnerSystem : EntitySystem
{
    [Dependency] private readonly IRobustRandom _random = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<TimedSpawnerComponent, ComponentInit>(OnSpawnerInit);
        SubscribeLocalEvent<TimedSpawnerComponent, ComponentShutdown>(OnTimedSpawnerShutdown);
    }

    // Omu start - RT276.0.6
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var timerQuery = EntityQueryEnumerator<TimedSpawnerComponent, TransformComponent>();
        while (timerQuery.MoveNext(out var uid, out var spawner, out var transform))
        {
            if (!spawner.Enabled)
                continue;
            spawner.Timer += TimeSpan.FromSeconds(frameTime);
            if (spawner.Timer < spawner.IntervalSeconds)
                continue;
            spawner.Timer -= spawner.IntervalSeconds;
            // Reset the timer and spawn entities
            spawner.TokenSource?.Cancel();
            spawner.TokenSource = new CancellationTokenSource();
            OnTimerFired(uid, spawner);
        }
    }
    // Omu end - RT276.0.6

    private void OnSpawnerInit(EntityUid uid, TimedSpawnerComponent component, ComponentInit args)
    {
        // Omu start - RT276.0.6
        //component.TokenSource?.Cancel();
        //component.TokenSource = new CancellationTokenSource();
        //uid.SpawnRepeatingTimer(TimeSpan.FromSeconds(component.IntervalSeconds), () => OnTimerFired(uid, component), component.TokenSource.Token);
        component.Enabled = true;
        // Omu end - RT276.0.6
    }

    private void OnTimerFired(EntityUid uid, TimedSpawnerComponent component)
    {
        if (!_random.Prob(component.Chance))
            return;

        var number = _random.Next(component.MinimumEntitiesSpawned, component.MaximumEntitiesSpawned);
        var coordinates = Transform(uid).Coordinates;

        for (var i = 0; i < number; i++)
        {
            var entity = _random.Pick(component.Prototypes);
            // Shitmed Change Start
            var spawnedEnt = SpawnAtPosition(entity, coordinates);
            var ev = new SpawnerSpawnedEvent(spawnedEnt, HasComp<PettableFriendComponent>(spawnedEnt));
            RaiseLocalEvent(uid, ev);
            // Shitmed Change End
        }
    }

    private void OnTimedSpawnerShutdown(EntityUid uid, TimedSpawnerComponent component, ComponentShutdown args)
    {
        component.TokenSource?.Cancel();
    }
}
