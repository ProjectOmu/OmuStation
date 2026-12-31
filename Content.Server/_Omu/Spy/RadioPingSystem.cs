using Content.Server.Pinpointer;
using Content.Server.Radio.EntitySystems;
using Content.Shared._Omu.Spy;
using Content.Shared.Actions;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._Omu.Spy;

public sealed class RadioPingSystem : EntitySystem
{
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly RadioSystem _radio = default!;
    [Dependency] private readonly NavMapSystem _navMap = default!;
    [Dependency] private readonly IPrototypeManager _prototypeManager = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RadioPingComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<RadioPingComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<RadioPingComponent, RadioPingEvent>(OnTrigger);
    }

    private void OnMapInit(EntityUid uid, RadioPingComponent comp, MapInitEvent args)
    {
        _actions.AddAction(uid, ref comp.Target, comp.Action);
    }

    private void OnShutdown(EntityUid uid, RadioPingComponent comp, ComponentShutdown args)
    {
        _actions.RemoveAction(uid, comp.Target);
    }

    private void OnTrigger(EntityUid uid, RadioPingComponent comp, RadioPingEvent args)
    {
        var posText = FormattedMessage.RemoveMarkupOrThrow(_navMap.GetNearestBeaconString(uid));

        var sender = Loc.GetString(comp.MessageSender, ("user", uid), ("title", comp.TargetTitle));

        var pos = _transform.GetMapCoordinates(uid);

        if (pos.MapId != MapId.Nullspace)
        {
            var x = (int) pos.Position.X;
            var y = (int) pos.Position.Y;
            posText += $" ({x}, {y})";
        }

        var message = Loc.GetString(comp.Message, ("user", uid), ("position", posText));

        _radio.SendRadioMessage(uid, message, _prototypeManager.Index(comp.RadioChannel), uid, senderName: sender);

        args.Handled = true;
    }
}
