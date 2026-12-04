// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Goobstation.Common.Speech; // Omu
using Content.Shared.Clothing.Components; // Omu
using Content.Shared.Inventory; // Omu
using Content.Shared.Inventory.Events;
using Content.Shared.Speech;

namespace Content.Shared._Goobstation.Speech;

/// <summary>
/// System that replace your speech sound when you wearing specific clothing
/// </summary>
public sealed class SpeechSoundsReplacerSystem : EntitySystem
{
    [Dependency] private readonly InventorySystem _inventory = default!; // Omu

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SpeechSoundsReplacerComponent, GotEquippedEvent>(OnEquip);
        SubscribeLocalEvent<SpeechSoundsReplacerComponent, GotUnequippedEvent>(OnUnequip);
        SubscribeLocalEvent<InventoryComponent, GetBarkSourceEntityEvent>(OnGetBarkSource); // Omu
    }

    private void OnEquip(Entity<SpeechSoundsReplacerComponent> replacer, ref GotEquippedEvent args)
    {
        if (EntityManager.TryGetComponent<SpeechComponent>(args.Equipee, out var speech))
        {
            replacer.Comp.PreviousSound = speech.SpeechSounds;
            speech.SpeechSounds = replacer.Comp.SpeechSounds;
        }
    }

    private void OnUnequip(Entity<SpeechSoundsReplacerComponent> replacer, ref GotUnequippedEvent args)
    {
        if (EntityManager.TryGetComponent<SpeechComponent>(args.Equipee, out var speech))
        {
            speech.SpeechSounds = replacer.Comp.PreviousSound;
            replacer.Comp.PreviousSound = null;
        }
    }

    // Omu start
    private void OnGetBarkSource(Entity<InventoryComponent> ent, ref GetBarkSourceEntityEvent args)
    {
        if (args.Ent != null)
            return;

        var slots = _inventory.GetSlotEnumerator((ent, ent.Comp), SlotFlags.MASK);
        while (slots.NextItem(out var item))
        {
            if (!HasComp<SpeechSoundsReplacerComponent>(item)
                || TryComp<MaskComponent>(item, out var mask) && mask.IsToggled)
                continue;

            args.Ent = item;
            return;
        }
    }
    // Omu end
}