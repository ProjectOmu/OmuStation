using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Omu.Common.Wraith.Components;

/// <summary>
/// A marker component for a Harbinger Wraith
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class HarbingerComponent : Component
{
    /// <summary>
    /// The entity prototype spawned when absorbing a corpse.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public EntProtoId SmokeProto = "WraithInstantEffectBerserkGas";
}
