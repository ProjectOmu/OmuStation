// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using Content.Omu.Shared.CommandConsole;
using Content.Shared.Access.Systems;
using Content.Shared.CCVar;
using Content.Shared.Chat;
using Content.Shared.Communications;
using Robust.Client.UserInterface;
using Robust.Shared.Configuration;

namespace Content.Omu.Client.CommandConsole.UI;

public sealed class CommandConsoleBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    [Dependency] private readonly IConfigurationManager _cfg = default!;

    private CommandConsoleWindow? _window;

    protected override void Open()
    {
        base.Open();

        var maxLength = _cfg.GetCVar(CCVars.ChatMaxAnnouncementLength);
        _window = this.CreateWindow<CommandConsoleWindow>();
        _window.Console = Owner;
        _window.SetMaxLength(maxLength);
        if (EntMan.TryGetComponent<CommandConsoleComponent>(Owner, out var console))
        {
            _window.AlertSwitchLocked = console.AlertLocked;
            _window.ShuttleSwitchLocked = console.ShuttleLocked;
        }

        _window.OnAnnounce += message =>
        {
            var text = SharedChatSystem.SanitizeAnnouncement(message, maxLength);
            SendMessage(new CommunicationsConsoleAnnounceMessage(text));
        };
        _window.OnBroadcast += message => SendMessage(new CommunicationsConsoleBroadcastMessage(message));
        _window.OnAlertLevel += level => SendMessage(new CommunicationsConsoleSelectAlertLevelMessage(level));
        _window.OnShuttle += call => SendMessage(call
            ? new CommunicationsConsoleCallEmergencyShuttleMessage()
            : new CommunicationsConsoleRecallEmergencyShuttleMessage());
        _window.OnSendRequest += (id, reason) => SendMessage(new CommandRequestSendMessage(id, reason));
        _window.OnSign += () => SendMessage(new CommandRequestSignMessage());
        _window.OnDeny += () => SendMessage(new CommandRequestDenyMessage());
        _window.OnDegauss += () => SendMessage(new ScreenDegaussMessage());

        UpdateIdCard();
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is not CommunicationsConsoleInterfaceState comms)
            return;

        UpdateIdCard();
        _window?.UpdateComms(comms);
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);

        if (message is CommandConsoleErrorMessage error)
        {
            _window?.ShowError(error.Text);
            return;
        }

        if (message is not CommandConsoleStateMessage state)
            return;

        UpdateIdCard();
        _window?.UpdateRequests(state);
    }

    private void UpdateIdCard()
    {
        if (_window == null)
            return;

        var user = PlayerManager.LocalEntity;
        var (card, name, job) = LocalIdCard.Read(EntMan, user);
        var access = user is { } uid && EntMan.System<AccessReaderSystem>().IsAllowed(uid, Owner);
        _window.SetOperator(user, card, name, job, access);
    }
}
