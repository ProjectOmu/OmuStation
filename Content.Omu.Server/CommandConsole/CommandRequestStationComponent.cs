// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using Content.Omu.Shared.CommandConsole;

namespace Content.Omu.Server.CommandConsole;

[RegisterComponent, Access(typeof(CommandConsoleSystem))]
public sealed partial class CommandRequestStationComponent : Component
{
    public CommandRequestVoteData? Vote;

    public readonly Dictionary<string, TimeSpan> Cooldowns = new();

    public readonly HashSet<string> Used = new();

    public readonly Dictionary<string, TimeSpan> Active = new();

    public TimeSpan AlertSince;

    public readonly List<CommandLogLine> Log = new();
}

public sealed class CommandRequestVoteData(string id, bool ending, int slots, EntityUid console)
{
    public readonly string Id = id;
    public readonly bool Ending = ending;
    public readonly EntityUid Console = console;
    public readonly CommandRequestSignature[] Signatures = new CommandRequestSignature[slots];
    public readonly HashSet<EntityUid> Users = new();
    public readonly HashSet<EntityUid> Consoles = new();
    public string RequestedBy = string.Empty;
    public string Reason = string.Empty;
    public CommandRequestStatus Status = CommandRequestStatus.Open;
    public TimeSpan? Until;
    public bool Approved;
    public int Paid;
}
