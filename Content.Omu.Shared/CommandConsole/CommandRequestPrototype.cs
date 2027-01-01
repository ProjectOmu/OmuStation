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

    /// <summary>Makes this a toggle, ended or recalled for an armory by sending it again.</summary>
    [DataField]
    public LocId? EndName;

    [DataField]
    public LocId? EndDescription;

    /// <summary>Announced when authorized, { $minutes } is Delay plus Transit. Null is Command radio only.</summary>
    [DataField]
    public LocId? Announcement;

    [DataField]
    public LocId? EndAnnouncement;

    /// <summary>Announces station-wide when the request is sent or cancelled.</summary>
    [DataField]
    public bool AnnounceOpen;

    [DataField]
    public Color Color = Color.Orange;

    [DataField(required: true)]
    public CommandRequestEffect Effect;

    [DataField]
    public string? AlertLevel;

    /// <summary>Key of the shuttle in the station's AlertArmoryStation shuttles.</summary>
    [DataField]
    public string? Armory;

    [DataField]
    public EntProtoId? GameRule;

    [DataField]
    public bool EscapePods;

    /// <summary>Airlocks get emergency access. Empty means every airlock.</summary>
    [DataField]
    public List<ProtoId<AccessLevelPrototype>> Doors = new();

    /// <summary>One access list per signature, every signature needs its own ID card and console.</summary>
    [DataField(required: true)]
    public List<List<ProtoId<AccessLevelPrototype>>> Signers = new();

    /// <summary>Signatures to end the request, defaults to Signers. One recalls an armory.</summary>
    [DataField]
    public List<List<ProtoId<AccessLevelPrototype>>>? EndSigners;

    [DataField]
    public TimeSpan Delay;

    [DataField]
    public TimeSpan EndDelay;

    /// <summary>Only added to the announced arrival time, doesn't delay the effect.</summary>
    [DataField]
    public TimeSpan Transit;

    [DataField]
    public SoundSpecifier? Voice;

    [DataField]
    public SoundSpecifier? AnnouncementSound;

    /// <summary>Time to collect signatures before the request times out and refunds. Zero never times out.</summary>
    [DataField]
    public TimeSpan Expiry;

    /// <summary>Starts when the request takes effect, or when a toggle is ended. Ignored with OneTime.</summary>
    [DataField]
    public TimeSpan Cooldown;

    /// <summary>How long a toggle has to stay on before it can be ended or recalled.</summary>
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

    /// <summary>Admin review as Central Command after the last signature ending included.</summary>
    [DataField]
    public CommandRequestReview Review;

    [DataField]
    public string? NeedsAlert;

    /// <summary>Whether nuclear operatives declaring war is required for the request or locks it.</summary>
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
    Evacuation,
}

[Serializable, NetSerializable]
public enum CommandRequestReview : byte
{
    None,
    /// <summary>Goes through if no admin answers in two minutes, or immediate without admins.</summary>
    Auto,
    /// <summary>Declines unless an admin approves it within two minutes.</summary>
    Required,
}

[Serializable, NetSerializable]
public enum CommandRequestDuress : byte
{
    Any,
    Required,
    Blocked,
}
