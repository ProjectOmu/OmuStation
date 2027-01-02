using Content.Shared.Actions;
using Content.Shared.Radio;
using Robust.Shared.Prototypes;

namespace Content.Shared._Omu.Spy;

[RegisterComponent]
public sealed partial class RadioPingComponent : Component
{
    [DataField]
    public string Action = "ActionPingRadioChannel";

    [DataField]
    public ProtoId<RadioChannelPrototype> RadioChannel = "InternalAffairs";

    [DataField]
    public EntityUid? Target;

    [DataField]
    public string Message = "radio-ping-event-action";

    [DataField]
    public string MessageSender = "radio-ping-agent-name";

    [DataField]
    public string TargetTitle = "Agent";

}
public sealed partial class RadioPingEvent : InstantActionEvent;
