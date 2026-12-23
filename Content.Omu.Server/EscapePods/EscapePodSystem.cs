using Content.Goobstation.Server.Blob.GameTicking;
using Content.Omu.Common.EscapePods;
using Content.Omu.Shared.EscapePods;
using Content.Server._DV.CosmicCult;
using Content.Server._DV.CosmicCult.Components;
using Content.Server.AlertLevel;
using Content.Server.Parallax;
using Content.Server.Popups;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Systems;
using Content.Server.Station.Systems;
using Content.Shared.DoAfter;
using Content.Shared.GameTicking.Components;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Omu.Server.EscapePods;

public sealed class EscapePodSystem : EntitySystem
{
    private const float TravelTime = 20f; // pods arrival time in seconds. always applies including during evac
    private static readonly ResPath IslandPath = new("/Maps/_Omu/Nonstations/escape_island.yml");

    [Dependency] private readonly BiomeSystem _biome = default!;
    [Dependency] private readonly CosmicCultRuleSystem _cosmicCult = default!;
    [Dependency] private readonly EmergencyShuttleSystem _emergency = default!;
    [Dependency] private readonly IRobustRandom _random = default!;
    [Dependency] private readonly MapLoaderSystem _mapLoader = default!;
    [Dependency] private readonly PopupSystem _popup = default!;
    [Dependency] private readonly SharedDoAfterSystem _doAfter = default!;
    [Dependency] private readonly ShuttleSystem _shuttle = default!;
    [Dependency] private readonly StationSystem _station = default!;

    private EntityUid? _island;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<EscapePodConsoleComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeLocalEvent<EscapePodConsoleComponent, EscapePodLaunchDoAfterEvent>(OnLaunchDoAfter);
        SubscribeLocalEvent<EscapePodComponent, EscapePodEvacEvent>(OnEvac);
    }

    private void OnActivate(Entity<EscapePodConsoleComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        args.Handled = true;

        if (!ent.Comp.Unlocked || InLockdown(_station.GetOwningStation(ent)) || EvacBlocked())
        {
            _popup.PopupEntity(Loc.GetString("escape-pod-console-locked"), ent, args.User);
            return;
        }

        // pods only fly once
        if (!HasComp<EscapePodComponent>(Transform(ent).GridUid))
            return;

        var ev = new EscapePodLaunchDoAfterEvent();
        var doAfter = new DoAfterArgs(EntityManager, args.User, ent.Comp.LaunchDelay, ev, ent, ent)
        {
            BreakOnDamage = true,
            MultiplyDelay = false,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return;

        var user = Identity.Entity(args.User, EntityManager);
        _popup.PopupEntity(Loc.GetString("escape-pod-console-start"), ent, args.User);
        _popup.PopupEntity(Loc.GetString("escape-pod-console-start-others", ("user", user)),
            ent,
            Filter.PvsExcept(args.User),
            true);
    }

    private void OnLaunchDoAfter(Entity<EscapePodConsoleComponent> ent, ref EscapePodLaunchDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled
            || Transform(ent).GridUid is not { } pod
            || !HasComp<EscapePodComponent>(pod)
            || !TryLaunch(pod))
            return;

        args.Handled = true;
        RemComp<EscapePodComponent>(pod);
        _popup.PopupEntity(Loc.GetString("escape-pod-console-launch"), ent, PopupType.LargeCaution);
    }

    private void OnEvac(Entity<EscapePodComponent> ent, ref EscapePodEvacEvent args)
    {
        TryLaunch(ent);
    }

    public void Unlock(EntityUid station)
    {
        var query = EntityQueryEnumerator<EscapePodConsoleComponent>();
        while (query.MoveNext(out var uid, out var console))
        {
            if (_station.GetOwningStation(uid) == station)
                console.Unlocked = true;
        }
    }

    public bool InLockdown(EntityUid? station)
    {
        return TryComp<AlertLevelComponent>(station, out var alert)
            && alert.AlertLevels != null
            && alert.AlertLevels.Levels.TryGetValue(alert.CurrentLevel, out var level)
            && level.LockEscapePods;
    }

    // same things that recall the evac shuttle
    public bool EvacBlocked()
    {
        if (_emergency.EmergencyShuttleArrived)
            return false;

        var blobs = EntityQueryEnumerator<BlobRuleComponent, ActiveGameRuleComponent>();
        while (blobs.MoveNext(out var blob, out _))
        {
            if (blob.Stage != BlobStage.Default)
                return true;
        }

        var cults = EntityQueryEnumerator<CosmicCultRuleComponent, ActiveGameRuleComponent>();
        while (cults.MoveNext(out var cult, out _))
        {
            // only once stage 3 gets announced, otherwise the console would give the cult away early
            if (cult.CurrentTier >= 3 && cult.Tier3DelayTimer == null && _cosmicCult.CultistsAlive())
                return true;
        }

        return false;
    }

    private bool TryLaunch(EntityUid pod)
    {
        if (!TryComp<ShuttleComponent>(pod, out var shuttle)
            || InLockdown(_station.GetOwningStation(pod))
            || EvacBlocked()
            || !TryGetLanding(out var landing, out var angle))
            return false;

        _shuttle.FTLToCoordinates(pod, shuttle, landing, angle, hyperspaceTime: TravelTime);
        return true;
    }

    private bool TryGetLanding(out EntityCoordinates landing, out Angle angle)
    {
        landing = default;
        angle = default;

        // the island all escape pods fly to, only loaded when the first one launches
        if (!Exists(_island))
        {
            var options = new DeserializationOptions { InitializeMaps = true };
            if (!_mapLoader.TryLoadMap(IslandPath, out var map, out _, options))
                return false;

            // off in the map file, saving the map with it on breaks the water
            _biome.SetEnabled(map.Value.Owner);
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
        landing = new EntityCoordinates(_island.Value, _random.NextVector2(38f, 48f));
        angle = _random.NextAngle();
        return true;
    }
}
