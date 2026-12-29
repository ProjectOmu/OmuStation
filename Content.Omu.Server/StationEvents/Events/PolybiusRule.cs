// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Omu.Server.Arcade;
using Content.Omu.Server.StationEvents.Components;
using Content.Server.Arcade.BlockGame;
using Content.Server.Arcade.SpaceVillain;
using Content.Server.Cargo.Components;
using Content.Server.Cargo.Systems;
using Content.Server.Construction;
using Content.Server.Radio.EntitySystems;
using Content.Server.StationEvents.Events;
using Content.Shared.Administration.Logs;
using Content.Shared.Cargo;
using Content.Shared.Cargo.Components;
using Content.Shared.Database;
using Content.Shared.Doors.Components;
using Content.Shared.GameTicking.Components;
using Content.Shared.Maps;
using Content.Shared.Physics;
using Content.Shared.Popups;
using Content.Shared.Station.Components;
using Content.Shared.VendingMachines;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using System.Linq;

namespace Content.Omu.Server.StationEvents.Events;

public sealed class PolybiusRule : StationEventSystem<PolybiusRuleComponent>
{
    [Dependency] private readonly CargoSystem _cargo = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly RadioSystem _radio = default!;
    [Dependency] private readonly TurfSystem _turf = default!;
    [Dependency] private readonly ISharedAdminLogManager _adminLogger = default!; // Omu admin logging

    private static readonly Direction[] VendingMachineSides =
        [Direction.North, Direction.East, Direction.South, Direction.West];

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PolybiusArcadeComponent, ConstructionChangeEntityEvent>(OnArcadeTakenApart);
    }

    protected override void Started(EntityUid uid, PolybiusRuleComponent comp, GameRuleComponent gameRule,
        GameRuleStartedEvent args)
    {
        base.Started(uid, comp, gameRule, args);

        if (!TryGetRandomStation(out var station))
            return;

        var deliverFirst = RobustRandom.Prob(comp.DeliveryChance);
        if (deliverFirst && TryDeliver(station.Value, comp))
            return;

        bool spawnResult = TrySwapArcade(station.Value, comp.Prototype);
        if (!spawnResult && !deliverFirst)
            spawnResult = TryDeliver(station.Value, comp);

        if (!spawnResult)
            _adminLogger.Add(LogType.EventRan, LogImpact.Extreme, $"{ToPrettyString(uid):rule} failed to find a valid Polybius spawn location.", printCoords: true);
    }

    private bool TryDeliver(EntityUid station, PolybiusRuleComponent comp)
    {
        if (!TryComp<StationCargoOrderDatabaseComponent>(station, out var orders)
            || !TryComp<StationDataComponent>(station, out var stationData))
            return false;

        var product = Loc.GetString(comp.Product);
        var approver = Loc.GetString(comp.Approver);
        var requester = Loc.GetString(comp.Requester);
        var reason = Loc.GetString(comp.Reason);

        var order = new CargoOrderData(CargoSystem.GenerateOrderId(orders), comp.Prototype, product, 0, 1, requester,
            reason, comp.Account, 0);
        order.SetApproverData(approver, requester);
        order.Approved = true;

        if (!TrySendToTelepad((station, stationData), order)
            && !_cargo.AddAndApproveOrder(station,
                comp.Prototype,
                product,
                0,
                1,
                requester,
                reason,
                approver,
                orders,
                comp.Account,
                (station, stationData)))
        {
            _cargo.RemoveOrder(station, comp.Account, orders.NumOrdersCreated, orders);
            return false;
        }

        AnnounceApproval(station, comp, product, approver);
        return true;
    }

    private bool TrySendToTelepad(Entity<StationDataComponent> station, CargoOrderData order)
    {
        using var consoles = EntityQueryEnumerator<CargoOrderConsoleComponent, TransformComponent>();
        while (consoles.MoveNext(out var uid, out var console, out var xform))
        {
            if (StationSystem.GetOwningStation(uid, xform) != station.Owner)
                continue;

            var ev = new FulfillCargoOrderEvent(station, order, (uid, console));
            RaiseLocalEvent(ref ev);
            if (ev.Handled)
                return true;
        }

        return false;
    }

    private void AnnounceApproval(EntityUid station, PolybiusRuleComponent comp, string product, string approver)
    {
        var popup = Loc.GetString(comp.Popup, ("approver", approver));
        EntityUid? radioSource = null;

        using var consoles = EntityQueryEnumerator<CargoOrderConsoleComponent, TransformComponent>();
        while (consoles.MoveNext(out var console, out var consoleComp, out var xform))
        {
            if (consoleComp.Account != comp.Account
                || !xform.Anchored
                || StationSystem.GetOwningStation(console, xform) != station)
                continue;

            Audio.PlayPvs(comp.ApprovalSound, console);
            _popup.PopupEntity(popup, console, PopupType.Medium);
            radioSource ??= console;
        }

        if (radioSource is not { } source)
            return;

        var message = Loc.GetString("cargo-console-unlock-approved-order-broadcast",
            ("productName", product),
            ("orderAmount", 1),
            ("approver", approver),
            ("cost", Loc.GetString(comp.Cost)));
        _radio.SendRadioMessage(source, message, PrototypeManager.Index(comp.Account).RadioChannel, source,
            escapeMarkup: false);
    }

    private void OnArcadeTakenApart(Entity<PolybiusArcadeComponent> ent, ref ConstructionChangeEntityEvent args)
    {
        var xform = Transform(ent);
        if (StationSystem.GetOwningStation(ent, xform) is not { } station
            || MetaData(ent).EntityPrototype is not { } prototype)
            return;

        if (!TrySwapArcade(station, prototype.ID) && !TrySpawnBesideVendingMachine(station, prototype.ID))
            return;

        QueueDel(args.New);
        _popup.PopupCoordinates(Loc.GetString(ent.Comp.RespawnPopup), xform.Coordinates, PopupType.Medium);
    }

    private bool TrySpawnBesideVendingMachine(EntityUid station, EntProtoId prototype)
    {
        var spots = new List<(EntityCoordinates Coordinates, Angle Rotation)>();

        using var query = EntityQueryEnumerator<VendingMachineComponent, TransformComponent>();
        while (query.MoveNext(out var vending, out _, out var xform))
        {
            if (!xform.Anchored || StationSystem.GetOwningStation(vending, xform) != station)
                continue;

            foreach (var side in VendingMachineSides)
            {
                var coordinates = xform.Coordinates.Offset(side.ToVec());
                if (!_turf.TryGetTileRef(coordinates, out var tile)
                    || _turf.IsSpace(tile.Value)
                    || _turf.GetContentTileDefinition(tile.Value).IsSubFloor
                    || _turf.IsTileBlocked(tile.Value, CollisionGroup.MobMask)
                    || _turf.GetEntitiesInTile(coordinates).Any(HasComp<DoorComponent>))
                    continue;

                spots.Add((coordinates, xform.LocalRotation));
            }
        }

        if (spots.Count == 0)
            return false;

        var (spot, rotation) = RobustRandom.Pick(spots);
        SpawnAttachedTo(prototype, spot, rotation: rotation);

        _adminLogger.Add(LogType.EventRan, LogImpact.High, $"Spawned beside vending machine for PolybiusRule at Pos:{spot:coordinates}.", printCoords: true);
        return true;
    }

    private bool TrySwapArcade(EntityUid station, EntProtoId prototype)
    {
        var arcades = new List<EntityUid>();
        AddStationArcades<BlockGameArcadeComponent>(station, arcades);
        AddStationArcades<SpaceVillainArcadeComponent>(station, arcades);

        if (arcades.Count == 0)
            return false;

        var arcade = RobustRandom.Pick(arcades);
        var xform = Transform(arcade);
        var coordinates = xform.Coordinates;
        var rotation = xform.LocalRotation;

        Del(arcade);
        SpawnAttachedTo(prototype, coordinates, rotation: rotation);

        _adminLogger.Add(LogType.EventRan, LogImpact.High, $"Swapped arcade machine for PolybiusRule at Pos:{coordinates:coordinates}.", printCoords: true);
        return true;
    }

    private void AddStationArcades<T>(EntityUid station, List<EntityUid> arcades) where T : IComponent
    {
        using var query = EntityQueryEnumerator<T, TransformComponent>();
        while (query.MoveNext(out var arcade, out _, out var xform))
        {
            if (StationSystem.GetOwningStation(arcade, xform) != station
                || !_turf.TryGetTileRef(xform.Coordinates, out var tile)
                || _turf.GetContentTileDefinition(tile.Value).IsSubFloor)
                continue;

            arcades.Add(arcade);
        }
    }
}
