using Content.Server.Radio.EntitySystems;
using Content.Shared._Omu.Spy;
using Content.Shared.Actions;
using Content.Shared.Popups;
using Content.Shared.Radio.Components;
using NetCord;

namespace Content.Server._Omu.Spy;

public sealed class HiddenRadioSystem : EntitySystem
{
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly RadioDeviceSystem _radio = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HiddenMicrophoneToggleComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<HiddenMicrophoneToggleComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<HiddenMicrophoneToggleComponent, ToggleHiddenMicrophoneEvent>(OnToggle);
    }

    private void OnMapInit(EntityUid uid, HiddenMicrophoneToggleComponent comp, MapInitEvent args)
    {
        _actions.AddAction(uid, ref comp.Target, comp.Action);
    }

    private void OnShutdown(EntityUid uid, HiddenMicrophoneToggleComponent comp, ComponentShutdown args)
    {
        _actions.AddAction(uid, ref comp.Target, comp.Action);
    }

    private void OnToggle(EntityUid uid, HiddenMicrophoneToggleComponent comp, ToggleHiddenMicrophoneEvent args)
    {
        if(!TryComp<RadioMicrophoneComponent>(uid, out var microphone))
            return;

        _radio.ToggleRadioMicrophone(uid,uid,true,microphone);

        var str = microphone.Enabled
            ? Loc.GetString("hidden-microphone-toggle-enabled")
            : Loc.GetString("hidden-microphone-toggle-disabled");

        _popup.PopupEntity(str, uid, uid);
        _actions.SetToggled(args.Action.Owner, !microphone.Enabled); // the component on shows a disabled mic icon therefore invert
        args.Handled = true;
    }
}
