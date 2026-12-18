// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using System.Numerics;
using Robust.Client.UserInterface.Controls;

namespace Content.Omu.Client.CommandConsole.UI;

public sealed class ScrewButton : BaseButton
{
    private const float ButtonSize = 14f;

    public ScrewButton()
    {
        SetSize = new Vector2(ButtonSize, ButtonSize);
        MuteSounds = true;
        OnButtonDown += _ => CommandConsoleSounds.Play(CommandConsoleSounds.KeyPress.Down);
    }
}
