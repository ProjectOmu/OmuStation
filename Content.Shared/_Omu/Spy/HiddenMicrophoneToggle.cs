using Content.Shared.Actions;

namespace Content.Shared._Omu.Spy;

[RegisterComponent]
public sealed partial class HiddenMicrophoneToggleComponent : Component
{
    [DataField]
    public string Action = "ActionHiddenMicrophoneToggle";

    [DataField]
    public EntityUid? Target;
}

public sealed partial class ToggleHiddenMicrophoneEvent : InstantActionEvent;
