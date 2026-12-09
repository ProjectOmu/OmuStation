// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using Content.Shared.Access;
using Content.Shared.Cargo.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Omu.Shared.CommandConsole;

[Prototype]
public sealed partial class CommandRequestPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public LocId Description;

    [DataField]
    public LocId? EndName;

    [DataField]
    public LocId? EndDescription;

    [DataField]
    public LocId? Announcement;

    [DataField]
    public LocId? EndAnnouncement;

    [DataField]
    public bool AnnounceOpen;

    [DataField]
    public Color Color = Color.Orange;

    [DataField(required: true)]
    public CommandRequestEffect Effect;

    [DataField]
    public string? AlertLevel;

    [DataField]
    public string? Armory;

    [DataField]
    public EntProtoId? GameRule;

    [DataField]
    public List<ProtoId<AccessLevelPrototype>> Doors = new();

    [DataField(required: true)]
    public List<List<ProtoId<AccessLevelPrototype>>> Signers = new();

    [DataField]
    public List<List<ProtoId<AccessLevelPrototype>>>? EndSigners;

    [DataField]
    public TimeSpan Delay;

    [DataField]
    public TimeSpan EndDelay;

    [DataField]
    public TimeSpan Transit;

    [DataField]
    public SoundSpecifier? Voice;

    [DataField]
    public TimeSpan Expiry;

    [DataField]
    public TimeSpan Cooldown;

    [DataField]
    public TimeSpan MinActiveTime;

    [DataField]
    public bool OneTime;

    [DataField]
    public bool Reason;

    [DataField]
    public int Fee;

    [DataField]
    public ProtoId<CargoAccountPrototype> FeeAccount = "Cargo";

    [DataField]
    public CommandRequestReview Review;

    [DataField]
    public string? NeedsAlert;

    [DataField]
    public CommandRequestDuress Duress;

    public bool Toggles => EndName != null;

    public List<List<ProtoId<AccessLevelPrototype>>> SignersFor(bool ending)
    {
        return ending ? EndSigners ?? Signers : Signers;
    }

    public LocId NameFor(bool ending)
    {
        return ending ? EndName ?? Name : Name;
    }

    public LocId DescriptionFor(bool ending)
    {
        return ending ? EndDescription ?? Description : Description;
    }

    public TimeSpan DelayFor(bool ending)
    {
        return ending ? EndDelay : Delay;
    }
}

[Serializable, NetSerializable]
public enum CommandRequestEffect : byte
{
    AlertLevel,
    Armory,
    GameRule,
    EmergencyAccess,
    NukeCodes,
}

[Serializable, NetSerializable]
public enum CommandRequestReview : byte
{
    None,
    Auto,
    Required,
}

[Serializable, NetSerializable]
public enum CommandRequestDuress : byte
{
    Any,
    Required,
    Blocked,
}
