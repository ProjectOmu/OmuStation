using System.Numerics;
using Content.Server.AlertLevel;
using Content.Server.Parallax;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Systems;
using Content.Server.Station.Systems;
using Content.Shared._Starlight.Computers.PodConsole;
using Content.Shared.Popups;
using Content.Shared.Station.Components;
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server._Starlight.Computers.PodConsole;

public sealed class PodConsoleSystem : SharedPodConsoleSystem
{
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly BiomeSystem _biomes = default!;
    [Dependency] private readonly MapLoaderSystem _mapLoader = default!;
    [Dependency] private readonly SharedMapSystem _map = default!;
    [Dependency] private readonly ShuttleSystem _shuttle = default!;
    [Dependency] private readonly StationSystem _station = default!;

    private readonly ResPath _mapPath = new("Maps/_Omu/Nonstations/escape_island.yml");

    private EntityUid? _island;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PodConsoleComponent, PodLaunchDoAfterEvent>(OnLaunch);
        SubscribeLocalEvent<AlertLevelChangedEvent>(OnAlertLevelChanged);
    }

    private void OnLaunch(Entity<PodConsoleComponent> ent, ref PodLaunchDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        if (Transform(ent).GridUid is not { } grid
            || !TryComp<ShuttleComponent>(grid, out var shuttle)
            || !HasComp<EscapePodComponent>(grid)
            || !TryLaunch(grid, shuttle, 10f))
            return;

        args.Handled = true;
        RemComp<EscapePodComponent>(grid);
        RemCompDeferred<PodConsoleComponent>(ent);
        Popup.PopupEntity(Loc.GetString("pod-launching"), ent, PopupType.LargeCaution);
    }

    private void OnAlertLevelChanged(AlertLevelChangedEvent ev)
    {
        var lockdown = InLockdown(ev.Station);
        var query = EntityQueryEnumerator<PodConsoleComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var console, out var xform))
        {
            if (CompOrNull<StationMemberComponent>(xform.GridUid)?.Station != ev.Station)
                continue;

            console.Lockdown = lockdown;
            Dirty(uid, console);
        }
    }

    public bool InLockdown(EntityUid? station)
    {
        return TryComp<AlertLevelComponent>(station, out var alert)
            && alert.AlertLevels != null
            && alert.AlertLevels.Levels.TryGetValue(alert.CurrentLevel, out var level)
            && level.LockEscapePods;
    }

    // evac uses this too, so pods nobody launched still end up on the island instead of centcomm
    public bool TryLaunch(EntityUid grid, ShuttleComponent shuttle, float hyperspaceTime)
    {
        if (InLockdown(_station.GetOwningStation(grid)) || !TryGetLanding(out var landing, out var angle))
            return false;

        _shuttle.FTLToCoordinates(grid, shuttle, landing, angle, hyperspaceTime: hyperspaceTime);
        return true;
    }

    private bool TryGetLanding(out EntityCoordinates landing, out Angle angle)
    {
        landing = default;
        angle = default;

        // the island all escape pods fly to, only loaded when the first one launches
        if (!Exists(_island))
        {
            if (!_mapLoader.TryLoadMap(_mapPath, out var map, out _, new DeserializationOptions { InitializeMaps = true }))
                return false;

            _map.SetPaused(map.Value.Comp.MapId, false);
            // off in the map file, saving the map with it on breaks the water
            _biomes.SetEnabled(map.Value.Owner);
            _island = map;
        }

        // one FTLPoint per pod, deleted so the next one doesn't land on top
        var query = EntityQueryEnumerator<FTLBeaconComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.MapUid != _island)
                continue;

            landing = new EntityCoordinates(_island.Value, xform.LocalPosition.Floored());
            angle = xform.LocalRotation;
            Del(uid);
            return true;
        }

        // out of spots, crash somewhere in the water between the shore and the border
        landing = new EntityCoordinates(_island.Value, _random.NextAngle().RotateVec(new Vector2(_random.NextFloat(38f, 48f), 0f)));
        angle = _random.NextAngle();
        return true;
    }
}
