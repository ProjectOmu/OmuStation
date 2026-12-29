// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.StationEvents.Components;
using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.GameTicking.Components;

namespace Content.Server.StationEvents.Events;

public sealed class KudzuGrowthRule : StationEventSystem<KudzuGrowthRuleComponent>
{
    [Dependency] private readonly ISharedAdminLogManager _adminLogger = default!; // Omu admin logging
    protected override void Started(EntityUid uid, KudzuGrowthRuleComponent component, GameRuleComponent gameRule, GameRuleStartedEvent args)
    {
        base.Started(uid, component, gameRule, args);

        // Pick a place to plant the kudzu.
        if (!TryFindRandomTile(out var targetTile, out _, out var targetGrid, out var targetCoords))
            return;
        Spawn("Kudzu", targetCoords);
        Sawmill.Info($"Spawning a Kudzu at {targetTile} on {targetGrid}");
        _adminLogger.Add(LogType.EventRan, LogImpact.High, $"Spawning Kudzu for {ToPrettyString(uid):rule} at Pos:{targetCoords:coordinates}.", printCoords: true); // Omu - admin logging
    }
}
