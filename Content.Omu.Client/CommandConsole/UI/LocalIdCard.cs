// SPDX-FileCopyrightText: 2026 nazulinnn <249047870+nazulinnn@users.noreply.github.com>
// SPDX-License-Identifier: MIT

using Content.Shared.Access.Systems;
using Content.Shared.Silicons.Laws.Components;

namespace Content.Omu.Client.CommandConsole.UI;

internal static class LocalIdCard
{
    public static (EntityUid? Card, string Name, string Job) Read(IEntityManager entities, EntityUid? user)
    {
        if (user is not { } uid)
            return (null, string.Empty, string.Empty);

        if (!entities.System<SharedIdCardSystem>().TryFindIdCard(uid, out var card))
        {
            var name = entities.HasComponent<SiliconLawBoundComponent>(uid)
                ? entities.GetComponent<MetaDataComponent>(uid).EntityName
                : string.Empty;
            return (null, name, string.Empty);
        }

        var fullName = card.Comp.FullName ?? entities.GetComponent<MetaDataComponent>(uid).EntityName;
        return (card.Owner, fullName, card.Comp.LocalizedJobTitle ?? string.Empty);
    }
}
