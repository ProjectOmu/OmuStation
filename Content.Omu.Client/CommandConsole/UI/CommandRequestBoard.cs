// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Globalization;
using System.Linq;
using Content.Client.GameTicking.Managers;
using Content.Omu.Shared.CommandConsole;
using Content.Shared.Communications;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Omu.Client.CommandConsole.UI;

// things the desk console and handheld share, so they're always a big agreeable happy family
public sealed class CommandRequestBoard
{
    public const int WallScreenLetters = 10;
    private const string GreenAlert = "green";
    private const string DeltaAlert = "delta";

    public static readonly TimeSpan ErrorTime = TimeSpan.FromSeconds(6);

    public static readonly CommandRequestEffect[] GroupOrder =
    [
        CommandRequestEffect.AlertLevel,
        CommandRequestEffect.Armory,
        CommandRequestEffect.GameRule,
        CommandRequestEffect.EmergencyAccess,
        CommandRequestEffect.Evacuation,
        CommandRequestEffect.NukeCodes,
    ];

    private static readonly string[] WheelOrder = [GreenAlert, "blue", "red", "violet", "yellow", "cyan"];

    [Dependency] private readonly IEntityManager _entities = default!;
    [Dependency] private readonly ILocalizationManager _loc = default!;
    [Dependency] private readonly IPrototypeManager _prototype = default!;
    [Dependency] private readonly IGameTiming _timing = default!;

    private List<string> _levels = new();
    private string? _pickedFor;

    public CommandRequestBoard()
    {
        IoCManager.InjectDependencies(this);
    }

    public CommandConsoleStateMessage? State { get; set; }
    public string CurrentAlert { get; private set; } = string.Empty;
    public bool AlertHeld { get; private set; }
    public bool AlertWorks { get; private set; }
    public TimeSpan AlertFreeAt { get; private set; }
    public bool AlertSwitchLocked { get; set; }
    public List<string> Wheel { get; private set; } = new();
    public int Picked { get; set; } = -1;

    public bool Linked => State?.Access != CommandConsoleAccess.None;

    public string? PickedLevel => Picked >= 0 && Picked < Wheel.Count ? Wheel[Picked] : null;

    public bool AlertPending => !AlertHeld && PickedLevel is { } level && level != CurrentAlert;

    public string ShownLevel => AlertHeld ? CurrentAlert : PickedLevel ?? CurrentAlert;

    public bool AlertFlashing => CurrentAlert == DeltaAlert;

    public Color? AlertLamp => CurrentAlert switch
    {
        "" => null,
        GreenAlert => CommandConsoleColors.Green,
        DeltaAlert => FullBright(AlertColor(CurrentAlert)),
        _ => AlertColor(CurrentAlert),
    };

    // figures out what the alert controls can do. if centcomm is holding an alert status, ie. epsilon, delta, the wheel
    // locks. NaN timer means this console can't touch alerts at all
    public void UpdateComms(CommunicationsConsoleInterfaceState state)
    {
        _levels = state.AlertLevels ?? new List<string>();
        CurrentAlert = state.CurrentAlert ?? string.Empty;
        AlertHeld = AlertSwitchLocked || state.AlertLevels == null && !string.IsNullOrEmpty(state.CurrentAlert);
        AlertWorks = (state.AlertLevels != null || AlertHeld) && !float.IsNaN(state.CurrentAlertDelay);
        AlertFreeAt = _timing.CurTime + TimeSpan.FromSeconds(AlertWorks ? Math.Max(0, state.CurrentAlertDelay) : 0);
    }

    // color wheel ensures it colors in the correct colorful order. only snaps to the real level when the level
    // changes/set so it doesn't undo what you're scrolling to
    public void SyncWheel()
    {
        Wheel = (AlertHeld ? State?.DialLevels ?? new List<string>() : _levels)
            .OrderBy(level => Array.IndexOf(WheelOrder, level) is var index and >= 0 ? index : WheelOrder.Length)
            .ToList();

        if (_pickedFor == CurrentAlert && Picked < Wheel.Count)
            return;

        _pickedFor = CurrentAlert;
        Picked = Wheel.IndexOf(CurrentAlert);
    }

    public static string WallScreenText(string message)
    {
        var text = message.Trim();
        return text.Length > WallScreenLetters ? text[..WallScreenLetters] : text;
    }

    public TimeSpan ShiftTime(TimeSpan at)
    {
        var time = at - _entities.System<ClientGameTicker>().RoundStartTimeSpan;
        return time > TimeSpan.Zero ? time : TimeSpan.Zero;
    }

    public IEnumerable<CommandRequestPrototype> Requests()
    {
        if (State == null)
            yield break;

        foreach (var entry in State.Requests)
        {
            if (_prototype.TryIndex<CommandRequestPrototype>(entry.Id, out var proto))
                yield return proto;
        }
    }

    public CommandRequestEntry Entry(string id)
    {
        foreach (var entry in State?.Requests ?? [])
        {
            if (entry.Id == id)
                return entry;
        }

        return new CommandRequestEntry(id, CommandRequestStatus.Locked, null);
    }

    public CommandRequestStatus Status(CommandRequestEntry entry)
    {
        return entry.Status == CommandRequestStatus.Cooldown && entry.Until <= _timing.CurTime
            ? CommandRequestStatus.Ready
            : entry.Status;
    }

    public bool AlertLocked(CommandRequestPrototype proto)
    {
        return proto.Effect == CommandRequestEffect.AlertLevel
            && ((AlertHeld && proto.AlertLevel != CurrentAlert) || AlertFreeAt > _timing.CurTime);
    }

    // button greys out before you get refused.
    public bool CanSend(CommandRequestPrototype proto, CommandRequestStatus status, CommandRequestEntry entry)
    {
        if (State == null || State.Access == CommandConsoleAccess.SignOnly || AlertLocked(proto))
            return false;

        if (status == CommandRequestStatus.On)
        {
            if (entry.Until > _timing.CurTime)
                return false;

            return proto.Effect == CommandRequestEffect.Armory || State.Vote == null;
        }

        return status == CommandRequestStatus.Ready && State.Vote == null;
    }

    public (string Text, Color Color) Tag(CommandRequestPrototype proto,
        CommandRequestStatus status,
        CommandRequestEntry entry)
    {
        return status switch
        {
            CommandRequestStatus.Open => (Loc.GetString("command-console-tag-vote"), CommandConsoleColors.Amber),
            CommandRequestStatus.Review => (Loc.GetString("command-console-tag-review"), CommandConsoleColors.Amber),
            CommandRequestStatus.Inbound => (Loc.GetString("command-console-tag-inbound"), CommandConsoleColors.Green),
            CommandRequestStatus.On => (Loc.GetString("command-console-tag-on"), CommandConsoleColors.Green),
            CommandRequestStatus.Used => (Loc.GetString("command-console-tag-used"), CommandConsoleColors.Engraved),
            CommandRequestStatus.Cooldown =>
                (Clock(entry.Until - _timing.CurTime ?? TimeSpan.Zero), CommandConsoleColors.Engraved),
            CommandRequestStatus.Locked => (Need(proto, true), CommandConsoleColors.Red),
            CommandRequestStatus.Blocked => (Loc.GetString("command-console-tag-blocked"), CommandConsoleColors.Red),
            _ => (string.Empty, CommandConsoleColors.Engraved),
        };
    }

    public string Need(CommandRequestPrototype proto, bool tag)
    {
        if (proto.NeedsAlert != null && proto.NeedsAlert != CurrentAlert)
        {
            var level = AlertName(proto.NeedsAlert);
            return tag
                ? Loc.GetString("command-console-tag-need", ("need", level)).ToUpperInvariant()
                : Loc.GetString("command-console-need-alert", ("level", level));
        }

        if (proto.EscapePods)
            return AlertName(CurrentAlert).ToUpperInvariant();

        var required = proto.Duress == CommandRequestDuress.Required;
        if (tag)
            return Loc.GetString(required ? "command-console-tag-need-duress" : "command-console-tag-no-duress");

        return Loc.GetString(required ? "command-console-need-duress" : "command-console-need-no-duress");
    }

    public string AlertName(string level)
    {
        return _loc.TryGetString($"alert-level-{level}", out var name) ? name : level;
    }

    public Color AlertColor(string level)
    {
        return State?.AlertColors.GetValueOrDefault(level, Color.White) ?? Color.White;
    }

    public static Color FullBright(Color color)
    {
        var peak = MathF.Max(color.R, MathF.Max(color.G, color.B));
        return peak > 0 ? new Color(color.R / peak, color.G / peak, color.B / peak) : color;
    }

    public static string Clock(TimeSpan time)
    {
        if (time < TimeSpan.Zero)
            time = TimeSpan.Zero;

        return $"{(int) time.TotalMinutes:00}:{time.Seconds:00}";
    }

    public static string Spesos(int amount)
    {
        return amount.ToString("#,0", CultureInfo.InvariantCulture);
    }
}
