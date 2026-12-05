// SPDX-License-Identifier: MIT

using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Omu.Shared.Billiards;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class BilliardsCueBallComponent : Component
{
    [DataField, AutoNetworkedField]
    public SoundSpecifier? Sound;
}
