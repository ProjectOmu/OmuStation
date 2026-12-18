// SPDX-License-Identifier: MIT

using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Omu.Shared.ArmWrestling;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[AutoGenerateComponentPause]
public sealed partial class ArmWrestlingTableComponent : Component
{
    [ViewVariables, AutoNetworkedField]
    public List<ArmWrestlingSide> Sides = new() { new(), new() };

    [ViewVariables, AutoNetworkedField]
    public int Seed;

    [ViewVariables, AutoNetworkedField]
    public int Round;

    [ViewVariables, AutoNetworkedField]
    public float Balance;

    [ViewVariables, AutoPausedField, AutoNetworkedField]
    public TimeSpan? RoundStart;

    [ViewVariables]
    public int Announced;

    [DataField]
    public int StartLength = 4;

    [DataField]
    public int MaxLength = 8;

    [DataField]
    public float Push = 0.25f;

    [DataField]
    public float PushGrowth = 0.05f;

    [DataField]
    public TimeSpan Countdown = TimeSpan.FromSeconds(3);

    [DataField]
    public TimeSpan RoundPause = TimeSpan.FromSeconds(0.6);

    [DataField]
    public TimeSpan LateInputGrace = TimeSpan.FromSeconds(0.1);

    [DataField]
    public TimeSpan KnockdownTime = TimeSpan.FromSeconds(2);

    [DataField]
    public Angle MaxLean = Angle.FromDegrees(25);

    [DataField]
    public float LeanRate = 8f;

    [DataField]
    public float CountdownDrop = 0.45f;

    [DataField]
    public SoundSpecifier KeySound = new SoundPathSpecifier("/Audio/Machines/quickbeep.ogg",
        AudioParams.Default.WithVolume(3f));

    [DataField]
    public SoundSpecifier FumbleSound = new SoundPathSpecifier("/Audio/Machines/custom_deny.ogg");

    [DataField]
    public SoundSpecifier RoundSound = new SoundPathSpecifier("/Audio/Effects/thudswoosh.ogg");

    [DataField]
    public SoundSpecifier WinSound = new SoundPathSpecifier("/Audio/Effects/woodenclosetclose.ogg");
}

[Serializable, NetSerializable]
public readonly record struct ArmWrestlingSide(NetEntity? Wrestler, int Progress, int Fumbles, TimeSpan? Finished);
