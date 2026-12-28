using Robust.Shared.GameStates;

namespace Content.Goobstation.Shared.Wraith.WraithPoints;

[RegisterComponent, NetworkedComponent]
public sealed partial class ActionWraithPointsComponent : Component
{
    /// <summary>
    /// The amount of WP to reduce from the entity on action use
    /// </summary>
    [DataField(required: true)]
    public int WpConsume;

    [DataField]
    public LocId Popup = "wraith-action-generic-fail";
    // Omu edit start
    /// <summary>
    /// The number of corpses absorbed to use the action. Corpses are not consumed when using the action.
    /// </summary>
    [DataField]
    public int CorpsesRequired = 0;
    /// <summary>
    /// The message popup for when someone tries using the action without having met the corpse requirement.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public LocId CorpsesRequiredPopup = "wraith-action-corpses-required-fail"; // Omu edit end
}
