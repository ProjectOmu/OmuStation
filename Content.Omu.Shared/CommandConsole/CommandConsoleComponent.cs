// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

namespace Content.Omu.Shared.CommandConsole;

[RegisterComponent]
public sealed partial class CommandConsoleComponent : Component
{
    [DataField]
    public CommandConsoleAccess Access = CommandConsoleAccess.Full;

    [DataField]
    public bool AlertLocked;

    [DataField]
    public bool ShuttleLocked;

    [DataField]
    public Color ShellColor = Color.FromHex("#41579A");

    [DataField]
    public Color KeyColor = Color.FromHex("#464966");
}
