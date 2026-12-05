using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Omu.Common.Wraith.Components;

/// <summary>
/// A marker component for a Harbinger Wraith
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class HarbingerComponent : Component
{
    [DataField]
    public EntProtoId CorporealEffect = "Corporeal";

    [ViewVariables]
    public EntProtoId SmokeProto = "WraithInstantEffectBerserkGas";
}
