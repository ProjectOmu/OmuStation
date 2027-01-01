// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Linq;
using Content.Omu.Server.EscapePods;
using Content.Omu.Shared.CommandConsole;
using Content.Server._Starlight.Administration.Systems;
using Content.Server._Starlight.AlertArmory;
using Content.Server.Administration.Logs;
using Content.Server.Administration.Managers;
using Content.Server.AlertLevel;
using Content.Server.Chat.Managers;
using Content.Server.Chat.Systems;
using Content.Server.Communications;
using Content.Server.GameTicking;
using Content.Server.GameTicking.Rules.Components;
using Content.Server.Nuke;
using Content.Server.Radio.EntitySystems;
using Content.Server.RoundEnd;
using Content.Server.Station.Systems;
using Content.Shared.Access;
using Content.Shared.Access.Systems;
using Content.Shared.Cargo;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.CCVar;
using Content.Shared.Communications;
using Content.Shared.Database;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Shared.Radio;
using Content.Shared.Station.Components;
using Content.Shared.Toggleable;
using Robust.Server.GameObjects;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Omu.Server.CommandConsole;

public sealed class CommandConsoleSystem : EntitySystem
{
    private const int LogLimit = 60;
    private static readonly TimeSpan ReviewWait = TimeSpan.FromMinutes(2);
    private static readonly ProtoId<AccessLevelPrototype> CommandAccess = "Command";
    private static readonly ProtoId<RadioChannelPrototype> CommandChannel = "Command";
    private static readonly ProtoId<CargoAccountPrototype> CargoAccount = "Cargo";
    private static readonly SoundSpecifier ReviewAlarm = new SoundPathSpecifier("/Audio/Misc/adminlarm.ogg");
    private static readonly SoundSpecifier ApproveSound = new SoundPathSpecifier("/Audio/Effects/Cargo/ping.ogg");
    private static readonly SoundSpecifier DenySound = new SoundPathSpecifier("/Audio/Machines/custom_deny.ogg");

    [Dependency] private readonly AccessReaderSystem _access = default!;
    [Dependency] private readonly IAdminLogManager _adminLog = default!;
    [Dependency] private readonly IAdminManager _admins = default!;
    [Dependency] private readonly SharedAirlockSystem _airlock = default!;
    [Dependency] private readonly AlertLevelSystem _alertLevel = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly AlertArmorySystem _armory = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly IConfigurationManager _cfg = default!;
    [Dependency] private readonly AutoDiscordLogSystem _autoLog = default!;
    [Dependency] private readonly SharedCargoSystem _cargo = default!;
    [Dependency] private readonly ChatSystem _chat = default!;
    [Dependency] private readonly IChatManager _chatManager = default!;
    [Dependency] private readonly EscapePodSystem _escapePods = default!;
    [Dependency] private readonly GameTicker _gameTicker = default!;
    [Dependency] private readonly SharedIdCardSystem _idCard = default!;
    [Dependency] private readonly NukeCodePaperSystem _nukeCodes = default!;
    [Dependency] private readonly IPrototypeManager _prototype = default!;
    [Dependency] private readonly RadioSystem _radio = default!;
    [Dependency] private readonly RoundEndSystem _roundEnd = default!;
    [Dependency] private readonly StationSystem _station = default!;
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly UserInterfaceSystem _ui = default!;

    private readonly List<Entity<CommandRequestStationComponent>> _stations = new();

    private TimeSpan? _shuttleArrival;
    private bool _evacBlocked;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CommandConsoleComponent, BoundUIOpenedEvent>(OnOpened);
        SubscribeLocalEvent<CommandConsoleComponent, CommandRequestSendMessage>(OnSend);
        SubscribeLocalEvent<CommandConsoleComponent, CommandRequestSignMessage>(OnSign);
        SubscribeLocalEvent<CommandConsoleComponent, CommandRequestDenyMessage>(OnDeny);
        SubscribeLocalEvent<CommandConsoleComponent, CommunicationsConsoleAnnounceMessage>(OnCommsAction);
        SubscribeLocalEvent<CommandConsoleComponent, CommunicationsConsoleSelectAlertLevelMessage>(OnCommsAction);
        SubscribeLocalEvent<CommandConsoleComponent, CommunicationsConsoleCallEmergencyShuttleMessage>(OnCommsAction);
        SubscribeLocalEvent<CommandConsoleComponent, CommunicationsConsoleRecallEmergencyShuttleMessage>(OnCommsAction);
        SubscribeLocalEvent<AlertLevelChangedEvent>(OnAlertLevelChanged);
        SubscribeLocalEvent<CommunicationConsoleAnnouncementEvent>(OnAnnouncement);
        SubscribeLocalEvent<RoundEndSystemChangedEvent>(OnRoundEndChanged);
        SubscribeLocalEvent<BankBalanceUpdatedEvent>(OnBalanceUpdated);
    }

    private void OnBalanceUpdated(ref BankBalanceUpdatedEvent ev)
    {
        if (TryComp<CommandRequestStationComponent>(ev.Station, out var comp))
            UpdateStation((ev.Station, comp));
    }

    // the voting system. open -> review -> inbound -> tada. this checks votes whose timer ran out and pushes them to
    // the next step
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        // nothing is raised when a blob dies or a cult gets announced, without this the open consoles would show the old status
        if (_escapePods.EvacBlocked() != _evacBlocked)
        {
            _evacBlocked = !_evacBlocked;
            var consoles = EntityQueryEnumerator<CommandConsoleComponent>();
            while (consoles.MoveNext(out var console, out var comp))
            {
                SendState((console, comp));
            }
        }

        var now = _timing.CurTime;
        _stations.Clear();
        var query = EntityQueryEnumerator<CommandRequestStationComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Vote is { Until: { } until } && until <= now)
                _stations.Add((uid, comp));
        }

        foreach (var station in _stations)
        {
            var comp = station.Comp;
            if (comp.Vote is not { } vote)
                continue;

            if (!_prototype.TryIndex<CommandRequestPrototype>(vote.Id, out var proto))
            {
                comp.Vote = null;
                continue;
            }

            switch (vote.Status)
            {
                case CommandRequestStatus.Open:
                    Expire(station, proto, vote);
                    break;
                case CommandRequestStatus.Review when proto.Review == CommandRequestReview.Auto:
                    AddLog(comp, CommandLogKind.CentComm,
                        Loc.GetString("command-console-log-auto",
                            ("request", Loc.GetString(proto.NameFor(vote.Ending)))));
                    StartInbound(station, proto, vote);
                    break;
                case CommandRequestStatus.Review:
                    Expire(station, proto, vote);
                    break;
                case CommandRequestStatus.Inbound:
                    Finish(station, proto, vote);
                    break;
            }

            UpdateStation(station);
        }
    }

    private void OnOpened(Entity<CommandConsoleComponent> ent, ref BoundUIOpenedEvent args)
    {
        if (IsConsoleKey(args.UiKey))
            SendState(ent);
    }

    // starts a vote. checks in order: sign-only console -> too soon to end -> locked -> vote already open -> alert
    // lockout -> access -> reason -> the big money. first one that fails refuses.
    private void OnSend(Entity<CommandConsoleComponent> ent, ref CommandRequestSendMessage args)
    {
        var user = args.Actor;
        if (!IsConsoleKey(args.UiKey)
            || !_prototype.TryIndex<CommandRequestPrototype>(args.Id, out var proto)
            || StationOf(ent) is not { } station)
        {
            return;
        }

        if (ent.Comp.Access == CommandConsoleAccess.SignOnly)
        {
            Refuse(ent, args.UiKey, user, Loc.GetString("command-console-popup-sign-only"));
            return;
        }

        var entry = Entry(station, proto);
        if (entry.Status == CommandRequestStatus.On && entry.Until > _timing.CurTime)
        {
            Refuse(ent, args.UiKey, user, Loc.GetString("command-console-popup-too-soon"));
            return;
        }

        if (entry.Status == CommandRequestStatus.On && proto.Effect == CommandRequestEffect.Armory)
        {
            Recall(ent, args.UiKey, station, proto, user);
            return;
        }

        if (entry.Status is not (CommandRequestStatus.Ready or CommandRequestStatus.On))
        {
            Refuse(ent, args.UiKey, user, Loc.GetString("command-console-popup-not-ready"));
            return;
        }

        if (station.Comp.Vote != null)
        {
            Refuse(ent, args.UiKey, user, Loc.GetString("command-console-popup-vote-open"));
            return;
        }

        if (proto.Effect == CommandRequestEffect.AlertLevel
            && TryComp<AlertLevelComponent>(station, out var alert)
            && !alert.IsSelectable
            && (entry.Status != CommandRequestStatus.On || alert.IsLevelLocked))
        {
            Refuse(ent, args.UiKey, user, Loc.GetString("command-console-popup-alert-held"));
            return;
        }

        var lockout = proto.Effect == CommandRequestEffect.AlertLevel ? _alertLevel.GetAlertLevelDelay(station) : 0f;
        if (lockout > 0)
        {
            var seconds = (int) MathF.Ceiling(lockout);
            Refuse(ent, args.UiKey, user, Loc.GetString("command-console-popup-alert-lockout", ("seconds", seconds)));
            return;
        }

        var ending = entry.Status == CommandRequestStatus.On;
        var signers = proto.SignersFor(ending);
        var vote = new CommandRequestVoteData(proto.ID, ending, signers.Count, ent);
        var slot = OpenSlot(signers, vote, user);
        if (slot < 0)
        {
            Refuse(ent, args.UiKey, user, Loc.GetString("command-console-popup-no-clearance"));
            return;
        }

        var reason = args.Reason.Trim();
        if (reason.Length > CommandRequestSendMessage.ReasonLimit)
            reason = reason[..CommandRequestSendMessage.ReasonLimit];

        if (proto.Reason && reason.Length == 0)
        {
            Refuse(ent, args.UiKey, user, Loc.GetString("command-console-popup-needs-reason"));
            return;
        }

        if (!ending && proto.Fee > 0)
        {
            var account = AccountName(proto);
            if (_cargo.GetBalanceFromAccount(station.Owner, proto.FeeAccount) < proto.Fee
                || !_cargo.TryAdjustBankAccount(station.Owner, proto.FeeAccount, -proto.Fee))
            {
                Refuse(ent, args.UiKey, user,
                    Loc.GetString("command-console-popup-no-funds", ("fee", proto.Fee), ("account", account)));
                return;
            }

            vote.Paid = proto.Fee;
            AddLog(station.Comp, CommandLogKind.Request,
                Loc.GetString("command-console-log-held", ("fee", proto.Fee), ("account", account)));
        }

        vote.RequestedBy = Signer(user);
        vote.Reason = reason;
        if (proto.Expiry > TimeSpan.Zero)
            vote.Until = _timing.CurTime + proto.Expiry;

        station.Comp.Vote = vote;
        Sign(vote, slot, user, ent);

        var title = Loc.GetString(proto.NameFor(ending));
        AddLog(station.Comp, CommandLogKind.Request, reason.Length > 0
            ? Loc.GetString("command-console-log-request-reason",
                ("request", title),
                ("name", vote.RequestedBy),
                ("reason", reason))
            : Loc.GetString("command-console-log-request", ("request", title), ("name", vote.RequestedBy)));
        AddSignedLog(station.Comp, title, vote);
        _adminLog.Add(LogType.Action,
            LogImpact.Medium,
            $"{ToPrettyString(user):player} requested {title} at {ToPrettyString(ent):entity}. Reason: {reason}");
        _autoLog.LogToDiscord($"requested {title}. Reason: {reason}", ToPrettyString(user).ToString());
        _chatManager.SendAdminAnnouncement(Loc.GetString("command-console-admin-request",
            ("name", vote.RequestedBy), ("request", title), ("reason", FormattedMessage.EscapeText(reason))));

        _radio.SendRadioMessage(ent, reason.Length > 0
            ? Loc.GetString("command-console-radio-request-reason", ("request", title), ("reason", reason))
            : Loc.GetString("command-console-radio-request", ("request", title)), CommandChannel, ent);

        if (proto.AnnounceOpen && !ending)
        {
            _chat.DispatchGlobalAnnouncement(Loc.GetString("command-console-announce-request", ("request", title)),
                colorOverride: proto.Color);
        }

        CheckSigned(station, proto, vote);
        UpdateStation(station);
    }

    // signatures. one per ID card, one per console. annie is insistent on that
    private void OnSign(Entity<CommandConsoleComponent> ent, ref CommandRequestSignMessage args)
    {
        var user = args.Actor;
        if (!IsConsoleKey(args.UiKey)
            || StationOf(ent) is not { } station
            || station.Comp.Vote is not { } vote
            || !_prototype.TryIndex<CommandRequestPrototype>(vote.Id, out var proto))
        {
            return;
        }

        if (ent.Comp.Access == CommandConsoleAccess.CentComm)
        {
            Approve(station, proto, vote, user);
            return;
        }

        if (vote.Status != CommandRequestStatus.Open)
        {
            Refuse(ent, args.UiKey, user, Loc.GetString("command-console-popup-not-signing"));
            return;
        }

        if (vote.Ids.Contains(SigningId(user)))
        {
            Refuse(ent, args.UiKey, user, Loc.GetString("command-console-popup-already-signed"));
            return;
        }

        if (vote.Consoles.Contains(ent))
        {
            Refuse(ent, args.UiKey, user, Loc.GetString("command-console-popup-same-console"));
            return;
        }

        var slot = OpenSlot(proto.SignersFor(vote.Ending), vote, user);
        if (slot < 0)
        {
            Refuse(ent, args.UiKey, user, Loc.GetString("command-console-popup-no-clearance"));
            return;
        }

        Sign(vote, slot, user, ent);

        var title = Loc.GetString(proto.NameFor(vote.Ending));
        AddSignedLog(station.Comp, title, vote);
        _adminLog.Add(LogType.Action,
            LogImpact.Medium,
            $"{ToPrettyString(user):player} signed {title} at {ToPrettyString(ent):entity}");

        CheckSigned(station, proto, vote);
        UpdateStation(station);
    }

    private void OnCommsAction<T>(Entity<CommandConsoleComponent> ent, ref T args) where T : BoundUserInterfaceMessage
    {
        if (_access.IsAllowed(args.Actor, ent))
            return;

        Refuse(ent, args.UiKey, args.Actor, Loc.GetString("comms-console-permission-denied"));
    }

    private void OnDeny(Entity<CommandConsoleComponent> ent, ref CommandRequestDenyMessage args)
    {
        var user = args.Actor;
        if (!IsConsoleKey(args.UiKey)
            || StationOf(ent) is not { } station
            || station.Comp.Vote is not { } vote
            || !_prototype.TryIndex<CommandRequestPrototype>(vote.Id, out var proto))
        {
            return;
        }

        if (vote.Status is not (CommandRequestStatus.Open or CommandRequestStatus.Review))
        {
            Refuse(ent, args.UiKey, user, Loc.GetString("command-console-popup-too-late"));
            return;
        }

        var centComm = ent.Comp.Access == CommandConsoleAccess.CentComm;
        if (!centComm && !_access.FindAccessTags(user).Contains(CommandAccess))
        {
            Refuse(ent, args.UiKey, user, Loc.GetString("command-console-popup-no-clearance"));
            return;
        }

        station.Comp.Vote = null;
        Refund(station, proto, vote);
        PlayAtConsoles(vote, DenySound);

        var title = Loc.GetString(proto.NameFor(vote.Ending));
        var name = Signer(user);
        AddLog(station.Comp, CommandLogKind.Cancelled, centComm
            ? Loc.GetString("command-console-log-denied", ("request", title))
            : Loc.GetString("command-console-log-cancelled", ("request", title), ("name", name)));
        _adminLog.Add(LogType.Action,
            LogImpact.Medium,
            $"{ToPrettyString(user):player} cancelled {title} at {ToPrettyString(ent):entity}");

        var radio = centComm
            ? Loc.GetString("command-console-radio-denied", ("request", title))
            : Loc.GetString("command-console-radio-cancelled", ("request", title));
        SendRadio(vote, radio);

        if (proto.AnnounceOpen && !vote.Ending)
            _chat.DispatchGlobalAnnouncement(radio, colorOverride: proto.Color);

        UpdateStation(station);
    }

    private void Approve(Entity<CommandRequestStationComponent> station,
        CommandRequestPrototype proto,
        CommandRequestVoteData vote,
        EntityUid user)
    {
        if (vote.Status is not (CommandRequestStatus.Open or CommandRequestStatus.Review) || vote.Approved)
            return;

        vote.Approved = true;

        var title = Loc.GetString(proto.NameFor(vote.Ending));
        var approved = Loc.GetString("command-console-log-approved", ("request", title));
        AddLog(station.Comp, CommandLogKind.CentComm, approved);
        _adminLog.Add(LogType.Action,
            LogImpact.High,
            $"{ToPrettyString(user):player} approved {title} as Central Command");
        _autoLog.LogToDiscord($"approved {title} as Central Command", ToPrettyString(user).ToString());

        if (vote.Status == CommandRequestStatus.Review)
            StartInbound(station, proto, vote);

        UpdateStation(station);
    }

    private void Recall(Entity<CommandConsoleComponent> console,
        Enum key,
        Entity<CommandRequestStationComponent> station,
        CommandRequestPrototype proto,
        EntityUid user)
    {
        var tags = _access.FindAccessTags(user);
        if (!proto.SignersFor(true).Any(slot => slot.Any(tags.Contains)))
        {
            Refuse(console, key, user, Loc.GetString("command-console-popup-no-clearance"));
            return;
        }

        if (proto.Armory == null || !_armory.RecallArmory(station, proto.Armory))
        {
            Refuse(console, key, user, Loc.GetString("command-console-popup-recall-failed"));
            return;
        }

        Retire(station.Comp, proto);

        var title = Loc.GetString(proto.NameFor(true));
        AddLog(station.Comp, CommandLogKind.Done, Loc.GetString("command-console-log-done-end", ("request", title)));
        _adminLog.Add(LogType.Action,
            LogImpact.Medium,
            $"{ToPrettyString(user):player} recalled {proto.ID} at {ToPrettyString(console):entity}");
        var done = Loc.GetString("command-console-radio-done", ("request", title));
        _radio.SendRadioMessage(console, done, CommandChannel, console);

        UpdateStation(station);
    }

    // did the shit pass? does the shit need admin review? if the shit needs admin review, admins got two minutes to
    // review the shit. gamma and sec ERT auto pass if nobody answers. nuke code just fizzles.
    private void CheckSigned(Entity<CommandRequestStationComponent> station,
        CommandRequestPrototype proto,
        CommandRequestVoteData vote)
    {
        if (vote.Signatures.Any(signature => signature.Name == null))
            return;

        var title = Loc.GetString(proto.NameFor(vote.Ending));
        if (proto.Review == CommandRequestReview.None || vote.Approved)
        {
            StartInbound(station, proto, vote);
            return;
        }

        if (proto.Review == CommandRequestReview.Auto && !_admins.ActiveAdmins.Any())
        {
            var auto = Loc.GetString("command-console-log-auto", ("request", title));
            AddLog(station.Comp, CommandLogKind.CentComm, auto);
            StartInbound(station, proto, vote);
            return;
        }

        vote.Status = CommandRequestStatus.Review;
        vote.Until = _timing.CurTime + ReviewWait;

        AddLog(station.Comp, CommandLogKind.CentComm, Loc.GetString("command-console-log-review", ("request", title)));
        _chatManager.SendAdminAlert(Loc.GetString("command-console-admin-review",
            ("request", title), ("name", vote.RequestedBy), ("reason", FormattedMessage.EscapeText(vote.Reason))));
        _audio.PlayGlobal(ReviewAlarm,
            Filter.Empty().AddPlayers(_admins.ActiveAdmins),
            false,
            AudioParams.Default.WithVolume(-8f));
    }

    // vote passed, delay timer triggers. announcement adds transit time on top so it states the proper "here it is on
    // station" time
    private void StartInbound(Entity<CommandRequestStationComponent> station,
        CommandRequestPrototype proto,
        CommandRequestVoteData vote)
    {
        var delay = proto.DelayFor(vote.Ending);
        vote.Status = CommandRequestStatus.Inbound;
        vote.Until = _timing.CurTime + delay;
        PlayAtConsoles(vote, ApproveSound);

        var title = Loc.GetString(proto.NameFor(vote.Ending));
        var minutes = (int) Math.Ceiling(delay.TotalMinutes);
        AddLog(station.Comp, CommandLogKind.Authorized,
            Loc.GetString("command-console-log-authorized", ("request", title), ("minutes", minutes)));
        _adminLog.Add(LogType.Action, LogImpact.High, $"{title} was authorized and takes effect in {delay}");
        _autoLog.LogToDiscord($"{title} was authorized");

        if ((vote.Ending ? proto.EndAnnouncement : proto.Announcement) == null)
        {
            SendRadio(vote, Loc.GetString("command-console-radio-authorized", ("request", title),
                ("signers", Signers(vote))));
            return;
        }

        if (proto.Effect != CommandRequestEffect.AlertLevel)
            Announce(station, proto, vote);
    }

    private void Announce(EntityUid station, CommandRequestPrototype proto, CommandRequestVoteData vote)
    {
        if ((vote.Ending ? proto.EndAnnouncement : proto.Announcement) is not { } text)
            return;

        var delay = proto.DelayFor(vote.Ending);
        var arrival = (int) Math.Ceiling((vote.Ending ? delay : delay + proto.Transit).TotalMinutes);
        // seconds are for abandon station, its 30s delay would show up as "1 minute"
        _chat.DispatchGlobalAnnouncement(Loc.GetString("command-console-announcement",
                ("text", Loc.GetString(text, ("minutes", arrival), ("seconds", (int) delay.TotalSeconds))),
                ("signers", Signers(vote))),
            // makes the announcement come from the station's name instead of defaulting to "Central Command Announcement" like the others
            sender: proto.EscapePods ? Name(station) : null,
            playSound: proto.Effect != CommandRequestEffect.AlertLevel,
            announcementSound: proto.AnnouncementSound,
            colorOverride: proto.Color);
    }

    private static string Signers(CommandRequestVoteData vote)
    {
        return string.Join(", ",
            vote.Signatures.Select(signature => FormattedMessage.EscapeText(signature.Name ?? string.Empty)));
    }

    private void Expire(Entity<CommandRequestStationComponent> station,
        CommandRequestPrototype proto,
        CommandRequestVoteData vote)
    {
        station.Comp.Vote = null;
        Refund(station, proto, vote);
        PlayAtConsoles(vote, DenySound);

        var title = Loc.GetString(proto.NameFor(vote.Ending));
        AddLog(station.Comp, CommandLogKind.Expired, Loc.GetString("command-console-log-expired", ("request", title)));
        SendRadio(vote, Loc.GetString("command-console-radio-expired", ("request", title)));
    }

    private void Finish(Entity<CommandRequestStationComponent> station,
        CommandRequestPrototype proto,
        CommandRequestVoteData vote)
    {
        station.Comp.Vote = null;
        Execute(station, proto, vote.Ending);
        if (proto.Effect == CommandRequestEffect.AlertLevel)
            Announce(station, proto, vote);

        var now = _timing.CurTime;
        if (vote.Ending)
            Retire(station.Comp, proto);
        else if (proto.Toggles && proto.Effect != CommandRequestEffect.AlertLevel)
            station.Comp.Active[proto.ID] = now;
        else if (!proto.Toggles)
            Retire(station.Comp, proto);

        var title = Loc.GetString(proto.NameFor(vote.Ending));
        AddLog(station.Comp, CommandLogKind.Done, vote.Ending
            ? Loc.GetString("command-console-log-done-end", ("request", title))
            : Loc.GetString("command-console-log-done", ("request", title)));
        _adminLog.Add(LogType.Action, LogImpact.High, $"{title} took effect");
        _autoLog.LogToDiscord($"{title} took effect");
    }

    private void Refund(EntityUid station, CommandRequestPrototype proto, CommandRequestVoteData vote)
    {
        if (vote.Paid > 0)
            _cargo.TryAdjustBankAccount(station, proto.FeeAccount, vote.Paid);
    }

    private string AccountName(CommandRequestPrototype proto)
    {
        return _prototype.TryIndex(proto.FeeAccount, out var account)
            ? Loc.GetString(account.Name)
            : proto.FeeAccount.Id;
    }

    // request is either used up for the shift or goes on cooldown
    private void Retire(CommandRequestStationComponent comp, CommandRequestPrototype proto)
    {
        comp.Active.Remove(proto.ID);

        if (proto.OneTime)
            comp.Used.Add(proto.ID);
        else if (proto.Cooldown > TimeSpan.Zero)
            comp.Cooldowns[proto.ID] = _timing.CurTime + proto.Cooldown;
    }

    private void Execute(Entity<CommandRequestStationComponent> station, CommandRequestPrototype proto, bool ending)
    {
        switch (proto.Effect)
        {
            case CommandRequestEffect.AlertLevel when proto.AlertLevel != null:
                if (TryComp<AlertLevelComponent>(station, out var alert))
                {
                    alert.CurrentDelay = _cfg.GetCVar(CCVars.GameAlertLevelChangeDelay);
                    alert.ActiveDelay = true;
                }

                var level = ending ? _alertLevel.GetDefaultLevel(station.Owner) : proto.AlertLevel;
                _alertLevel.SetLevel(station, level, true, false, true);
                break;
            case CommandRequestEffect.Armory when proto.Armory != null && !ending:
                _armory.SendArmory(station, proto.Armory);
                break;
            case CommandRequestEffect.GameRule when proto.GameRule is { } rule:
                _gameTicker.StartGameRule(rule.Id);
                break;
            case CommandRequestEffect.NukeCodes:
                _nukeCodes.SendNukeCodes(station);
                break;
            case CommandRequestEffect.EmergencyAccess:
                SetDoorAccess(station, proto, !ending);
                break;
            case CommandRequestEffect.Evacuation when proto.EscapePods:
                _escapePods.Unlock(station);
                break;
        }
    }

    private void SetDoorAccess(EntityUid station, CommandRequestPrototype proto, bool open)
    {
        var query = EntityQueryEnumerator<AirlockComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var airlock, out var xform))
        {
            if (CompOrNull<StationMemberComponent>(xform.GridUid)?.Station != station
                || HasComp<FirelockComponent>(uid))
                continue;

            if (proto.Doors.Count > 0
                && (!_access.GetMainAccessReader(uid, out var reader)
                    || !_access.AreAccessTagsAllowed(proto.Doors, reader.Value.Comp)))
            {
                continue;
            }

            _airlock.SetEmergencyAccess((uid, airlock), open);
        }
    }

    private void OnAlertLevelChanged(AlertLevelChangedEvent ev)
    {
        if (LifeStage(ev.Station) < EntityLifeStage.MapInitialized)
            return;

        var comp = EnsureComp<CommandRequestStationComponent>(ev.Station);
        comp.AlertSince = _timing.CurTime;

        var level = Loc.GetString($"alert-level-{ev.AlertLevel}");
        AddLog(comp, CommandLogKind.Alert, Loc.GetString("command-console-log-alert", ("level", level)));
        UpdateStation((ev.Station, comp));
    }

    private void OnAnnouncement(ref CommunicationConsoleAnnouncementEvent ev)
    {
        if (_station.GetOwningStation(ev.Uid) is not { } station)
            return;

        var comp = EnsureComp<CommandRequestStationComponent>(station);
        var name = ev.Sender is { } sender
            ? Signer(sender)
            : Loc.GetString("comms-console-announcement-unknown-sender");
        var announced = Loc.GetString("command-console-log-announce", ("name", name), ("text", ev.Text));
        AddLog(comp, CommandLogKind.Announce, announced);
        UpdateStation((station, comp));
    }

    private void OnRoundEndChanged(RoundEndSystemChangedEvent ev)
    {
        var arrival = _roundEnd.ExpectedCountdownEnd;
        var called = _shuttleArrival == null && arrival != null;
        var recalled = _shuttleArrival != null && arrival == null;
        _shuttleArrival = arrival;

        if (!called && !recalled)
            return;

        var text = Loc.GetString(called
            ? "command-console-log-shuttle-called"
            : "command-console-log-shuttle-recalled");
        _stations.Clear();
        var query = EntityQueryEnumerator<CommandRequestStationComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            _stations.Add((uid, comp));
        }

        foreach (var station in _stations)
        {
            AddLog(station.Comp, CommandLogKind.Shuttle, text);
            UpdateStation(station);
        }
    }

    private CommandRequestEntry Entry(Entity<CommandRequestStationComponent> station, CommandRequestPrototype proto)
    {
        var comp = station.Comp;
        if (comp.Vote is { } vote && vote.Id == proto.ID)
            return new CommandRequestEntry(proto.ID, vote.Status, vote.Until);

        // before used, so it still shows as locked if it was already approved
        if (proto.EscapePods && _escapePods.InLockdown(station))
            return new CommandRequestEntry(proto.ID, CommandRequestStatus.Locked, null);

        if (proto.EscapePods && _escapePods.EvacBlocked())
            return new CommandRequestEntry(proto.ID, CommandRequestStatus.Blocked, null);

        if (comp.Used.Contains(proto.ID))
            return new CommandRequestEntry(proto.ID, CommandRequestStatus.Used, null);

        if (OnSince(station, proto) is { } since)
            return new CommandRequestEntry(proto.ID, CommandRequestStatus.On, since + proto.MinActiveTime);

        if (comp.Cooldowns.TryGetValue(proto.ID, out var cooldown) && cooldown > _timing.CurTime)
            return new CommandRequestEntry(proto.ID, CommandRequestStatus.Cooldown, cooldown);

        var status = Unlocked(station, proto) ? CommandRequestStatus.Ready : CommandRequestStatus.Locked;
        return new CommandRequestEntry(proto.ID, status, null);
    }

    // "when was this alert, access, armory request activated?"
    private TimeSpan? OnSince(Entity<CommandRequestStationComponent> station, CommandRequestPrototype proto)
    {
        if (proto.Effect == CommandRequestEffect.AlertLevel)
        {
            var on = proto.Toggles && proto.AlertLevel != null && CurrentAlert(station) == proto.AlertLevel;
            return on ? station.Comp.AlertSince : null;
        }

        return station.Comp.Active.TryGetValue(proto.ID, out var since) ? since : null;
    }

    private bool Unlocked(EntityUid station, CommandRequestPrototype proto)
    {
        if (proto.NeedsAlert != null && CurrentAlert(station) != proto.NeedsAlert)
            return false;

        return proto.Duress switch
        {
            CommandRequestDuress.Required => DuressDeclared(),
            CommandRequestDuress.Blocked => !DuressDeclared(),
            _ => true,
        };
    }

    private string? CurrentAlert(EntityUid station)
    {
        return CompOrNull<AlertLevelComponent>(station)?.CurrentLevel;
    }

    // "nuclear duress" sounds much more official than "warops"
    private bool DuressDeclared()
    {
        var query = EntityQueryEnumerator<NukeopsRuleComponent>();
        while (query.MoveNext(out var nukeops))
        {
            if (nukeops.WarDeclaredTime != null)
                return true;
        }

        return false;
    }

    // each signature slot has a list of jobs allows to fill it. finds the first empty slot this person's ID fits
    private int OpenSlot(List<List<ProtoId<AccessLevelPrototype>>> signers, CommandRequestVoteData vote, EntityUid user)
    {
        var tags = _access.FindAccessTags(user);
        for (var index = 0; index < signers.Count; index++)
        {
            if (vote.Signatures[index].Name == null && signers[index].Any(tags.Contains))
                return index;
        }

        return -1;
    }

    private void Sign(CommandRequestVoteData vote, int slot, EntityUid user, EntityUid console)
    {
        vote.Signatures[slot] = new CommandRequestSignature(Signer(user));
        vote.Ids.Add(SigningId(user));
        vote.Consoles.Add(console);
    }

    private EntityUid SigningId(EntityUid user)
    {
        return _idCard.TryFindIdCard(user, out var id) ? id.Owner : user;
    }

    private string Signer(EntityUid user)
    {
        if (!_idCard.TryFindIdCard(user, out var id))
            return Name(user);

        var name = id.Comp.FullName ?? Name(user);
        return id.Comp.LocalizedJobTitle is { Length: > 0 } job
            ? Loc.GetString("command-console-signer", ("name", name), ("job", job))
            : name;
    }

    private void AddSignedLog(CommandRequestStationComponent comp, string title, CommandRequestVoteData vote)
    {
        var count = vote.Signatures.Count(signature => signature.Name != null);
        AddLog(comp, CommandLogKind.Signed, Loc.GetString("command-console-log-signed",
            ("request", title),
            ("count", count),
            ("total", vote.Signatures.Length),
            ("name", vote.Signatures.Last(signature => signature.Name != null).Name ?? string.Empty)));
    }

    private void AddLog(CommandRequestStationComponent comp, CommandLogKind kind, string text)
    {
        comp.Log.Add(new CommandLogLine(_gameTicker.RoundDuration(), kind, text));
        if (comp.Log.Count > LogLimit)
            comp.Log.RemoveAt(0);
    }

    private void SendRadio(CommandRequestVoteData vote, string message)
    {
        if (!Deleted(vote.Console))
            _radio.SendRadioMessage(vote.Console, message, CommandChannel, vote.Console);
    }

    private void Refuse(EntityUid console, Enum key, EntityUid user, string message)
    {
        _audio.PlayPvs(DenySound, console);
        _ui.ServerSendUiMessage(console, key, new CommandConsoleErrorMessage(message), user);
    }

    private void PlayAtConsoles(CommandRequestVoteData vote, SoundSpecifier sound)
    {
        foreach (var console in vote.Consoles)
        {
            if (Exists(console))
                _audio.PlayPvs(sound, console);
        }
    }

    private static bool IsConsoleKey(Enum key)
    {
        return key.Equals(CommunicationsConsoleUiKey.Key) || key.Equals(KeycardReaderUiKey.Key);
    }

    // "which station does this console belong to?" centcomm consoles aren't on one, so they follow whichever station
    // has a vote going
    private Entity<CommandRequestStationComponent>? StationOf(Entity<CommandConsoleComponent> console)
    {
        if (console.Comp.Access == CommandConsoleAccess.None)
            return null;

        var station = _station.GetOwningStation(console);
        if (station == null && console.Comp.Access == CommandConsoleAccess.CentComm)
            station = CentCommStation();

        return station is { } uid ? (uid, EnsureComp<CommandRequestStationComponent>(uid)) : null;
    }

    private Entity<CommandRequestStationComponent>? ShownStation(Entity<CommandConsoleComponent> console)
    {
        if (StationOf(console) is { } station)
            return station;

        return _station.GetOwningStation(console) is { } uid
            ? (uid, EnsureComp<CommandRequestStationComponent>(uid))
            : null;
    }

    private EntityUid? CentCommStation()
    {
        var query = EntityQueryEnumerator<CommandRequestStationComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Vote != null)
                return uid;
        }

        return _station.GetStations().FirstOrNull();
    }

    private void UpdateStation(Entity<CommandRequestStationComponent> station)
    {
        var vote = station.Comp.Vote;
        var query = EntityQueryEnumerator<CommandConsoleComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (ShownStation((uid, comp))?.Owner != station.Owner)
                continue;

            SendState((uid, comp));

            if (comp.Access == CommandConsoleAccess.SignOnly)
            {
                var waiting = vote is { Status: CommandRequestStatus.Open } && !vote.Consoles.Contains(uid);
                _appearance.SetData(uid, ToggleableVisuals.Enabled, waiting);
            }
        }
    }

    private void SendState(Entity<CommandConsoleComponent> console)
    {
        if (!_ui.IsUiOpen(console.Owner, CommunicationsConsoleUiKey.Key)
            && !_ui.IsUiOpen(console.Owner, KeycardReaderUiKey.Key)
            || ShownStation(console) is not { } station)
        {
            return;
        }

        var comp = station.Comp;
        var requests = _prototype.EnumeratePrototypes<CommandRequestPrototype>()
            .Select(proto => Entry(station, proto))
            .ToList();
        var vote = comp.Vote is { } data
            ? new CommandRequestVote(data.Id,
                data.Ending,
                data.RequestedBy,
                data.Reason,
                data.Signatures.ToList(),
                data.Status,
                data.Until,
                data.Approved)
            : null;
        var alertLevels = CompOrNull<AlertLevelComponent>(station)?.AlertLevels?.Levels
            ?? new Dictionary<string, AlertLevelDetail>();
        var alertColors = alertLevels.ToDictionary(level => level.Key, level => level.Value.Color);
        var dialLevels = alertLevels.Where(level => level.Value.Selectable).Select(level => level.Key).ToList();
        var funds = _cargo.GetBalanceFromAccount(station.Owner, CargoAccount);
        var message = new CommandConsoleStateMessage(requests,
            vote,
            DuressDeclared(),
            console.Comp.Access,
            comp.Log.ToList(),
            alertColors,
            dialLevels,
            comp.AlertSince,
            funds);

        _ui.ServerSendUiMessage(console.Owner, CommunicationsConsoleUiKey.Key, message);
        _ui.ServerSendUiMessage(console.Owner, KeycardReaderUiKey.Key, message);
    }
}
