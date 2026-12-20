// SPDX-License-Identifier: MIT

using Robust.Shared.GameStates;

namespace Content.Omu.Shared.ArmWrestling;

[RegisterComponent, UnsavedComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ArmWrestlerComponent : Component
{
    [ViewVariables, AutoNetworkedField]
    public EntityUid Table;

    [ViewVariables, AutoNetworkedField]
    public int Side;

    [ViewVariables]
    public Angle RestRotation;
}
