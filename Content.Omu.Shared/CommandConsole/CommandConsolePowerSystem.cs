// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using Content.Shared.Communications;
using Content.Shared.Power.Components;
using Content.Shared.Power.EntitySystems;
using Content.Shared.UserInterface;

namespace Content.Omu.Shared.CommandConsole;

public sealed class CommandConsolePowerSystem : EntitySystem
{
    [Dependency] private readonly SharedPowerReceiverSystem _power = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CommandConsoleComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<CommandConsoleComponent, ActivatableUIOpenAttemptEvent>(OnOpenAttempt);
        SubscribeLocalEvent<CommandConsoleComponent, BoundUserInterfaceMessageAttempt>(OnMessageAttempt);
    }

    private void OnMapInit(Entity<CommandConsoleComponent> ent, ref MapInitEvent args)
    {
        RemComp<ActivatableUIRequiresPowerComponent>(ent);
    }

    private void OnOpenAttempt(Entity<CommandConsoleComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (!_power.IsPowered(ent.Owner))
            args.Cancel();
    }

    private void OnMessageAttempt(Entity<CommandConsoleComponent> ent, ref BoundUserInterfaceMessageAttempt args)
    {
        if (args.UiKey is CommunicationsConsoleUiKey or KeycardReaderUiKey && !_power.IsPowered(ent.Owner))
            args.Cancel();
    }
}
