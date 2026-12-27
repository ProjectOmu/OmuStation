// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using Robust.Shared.GameStates;

namespace Content.Omu.Shared.CommandConsole;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ScreenMagnetismComponent : Component
{
    [DataField, AutoNetworkedField]
    public float Warp;

    [AutoNetworkedField]
    public TimeSpan? DegaussedAt;

    [AutoNetworkedField]
    public float DegaussStrength;

    [AutoNetworkedField]
    public float Seed;
}
