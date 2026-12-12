// SPDX-License-Identifier: MIT

using Content.Shared.Whitelist;
using Robust.Shared.Audio;

namespace Content.Omu.Server.Crewlet;

[RegisterComponent]
public sealed partial class CrewletSeedComponent : Component
{
    [DataField]
    public EntityWhitelist? Whitelist;

    [DataField]
    public TimeSpan Delay = TimeSpan.FromSeconds(5);

    [DataField]
    public LocId StartUserText = "crewlet-seed-start-user";

    [DataField]
    public LocId StartTargetText = "crewlet-seed-start-target";

    [DataField]
    public LocId SeedText = "crewlet-seed";

    [DataField]
    public SoundSpecifier SeedSound = new SoundPathSpecifier("/Audio/Voice/Slime/slime_squish.ogg");
}
