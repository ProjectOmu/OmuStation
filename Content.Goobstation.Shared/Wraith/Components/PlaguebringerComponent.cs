using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Goobstation.Shared.Wraith.Components;

/// <summary>
/// Marks entity as plaguebringer
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class PlaguebringerComponent : Component // Omu start
{
    [ViewVariables]
    public EntProtoId SmokeProto = "WraithInstantEffectToxicGas";
    // Omu end
}
