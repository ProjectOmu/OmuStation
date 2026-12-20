// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using Content.Omu.Shared.CommandConsole;
using Robust.Client.UserInterface;

namespace Content.Omu.Client.CommandConsole.UI;

public sealed class KeycardReaderBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private KeycardReaderWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<KeycardReaderWindow>();
        _window.Console = Owner;
        _window.OnSign += () => SendMessage(new CommandRequestSignMessage());
        _window.OnDeny += () => SendMessage(new CommandRequestDenyMessage());
        _window.OnDegauss += () => SendMessage(new ScreenDegaussMessage());
        UpdateIdCard();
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
        var user = PlayerManager.LocalEntity;
        var (card, name, job) = LocalIdCard.Read(EntMan, user);
        _window?.SetOperator(user, card, name, job);
    }
}
