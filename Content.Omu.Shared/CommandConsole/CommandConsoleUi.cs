// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using Robust.Shared.Serialization;

namespace Content.Omu.Shared.CommandConsole;

[Serializable, NetSerializable]
public enum KeycardReaderUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum CommandConsoleAccess : byte
{
    None,
    Full,
    SignOnly,
    CentComm,
}

[Serializable, NetSerializable]
public enum CommandRequestStatus : byte
{
    Ready,
    Locked,
    Blocked,
    Cooldown,
    Used,
    Open,
    Review,
    Inbound,
    On,
}

[Serializable, NetSerializable]
public enum CommandLogKind : byte
{
    Announce,
    Alert,
    Shuttle,
    Request,
    Signed,
    CentComm,
    Authorized,
    Cancelled,
    Expired,
    Done,
}

[Serializable, NetSerializable]
public readonly record struct CommandRequestEntry(string Id, CommandRequestStatus Status, TimeSpan? Until);

[Serializable, NetSerializable]
public readonly record struct CommandRequestSignature(string? Name);

[Serializable, NetSerializable]
public readonly record struct CommandLogLine(TimeSpan Time, CommandLogKind Kind, string Text);

[Serializable, NetSerializable]
public sealed record CommandRequestVote(
    string Id,
    bool Ending,
    string RequestedBy,
    string Reason,
    List<CommandRequestSignature> Signatures,
    CommandRequestStatus Status,
    TimeSpan? Until,
    bool Approved);

[Serializable, NetSerializable]
public sealed class CommandConsoleStateMessage(
    List<CommandRequestEntry> requests,
    CommandRequestVote? vote,
    bool duress,
    CommandConsoleAccess access,
    List<CommandLogLine> log,
    Dictionary<string, Color> alertColors,
    List<string> dialLevels,
    TimeSpan alertSince,
    int funds) : BoundUserInterfaceMessage
{
    public readonly int Funds = funds;
    public readonly List<CommandRequestEntry> Requests = requests;
    public readonly CommandRequestVote? Vote = vote;
    public readonly bool Duress = duress;
    public readonly CommandConsoleAccess Access = access;
    public readonly List<CommandLogLine> Log = log;
    public readonly Dictionary<string, Color> AlertColors = alertColors;
    public readonly List<string> DialLevels = dialLevels;
    public readonly TimeSpan AlertSince = alertSince;
}

[Serializable, NetSerializable]
public sealed class CommandRequestSendMessage(string id, string reason) : BoundUserInterfaceMessage
{
    public const int ReasonLimit = 120;

    public readonly string Id = id;
    public readonly string Reason = reason;
}

[Serializable, NetSerializable]
public sealed class CommandConsoleErrorMessage(string text) : BoundUserInterfaceMessage
{
    public readonly string Text = text;
}

[Serializable, NetSerializable]
public sealed class CommandRequestSignMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class CommandRequestDenyMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class ScreenDegaussMessage : BoundUserInterfaceMessage;
