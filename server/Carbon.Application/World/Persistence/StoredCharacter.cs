// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Identity.Characters;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;
using Carbon.Items.Serialization;
using Carbon.Progression.Characters;
using Carbon.Progression.Serialization;

namespace Carbon.Application.World.Persistence;

/// <summary>Reads a stored record back into the bag and the progression of a character who joins.</summary>
internal static class StoredCharacter
{
    /// <summary>
    /// Loads the record's inventory into <paramref name="inventory"/>; a record without a readable inventory gets the
    /// starter loadout of its class (nothing for a classless character, ADR-030) and is returned flagged
    /// <see cref="CharacterTraits.StarterLoadoutGranted"/>.
    /// </summary>
    public static CharacterRecord LoadInventory(CharacterRecord character, InventoryContainer inventory)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (InventoryBinaryCodec.TryDeserializeInto(character.InventoryBlob, inventory))
        {
            return character;
        }

        if (character.Class == HeroArchetypeClass.None)
        {
            inventory.Clear();
        }
        else
        {
            StarterGameCatalog.GrantStarterLoadout(inventory, (byte)character.Class);
        }

        return character with { Flags = character.Flags | CharacterTraits.StarterLoadoutGranted };
    }

    /// <summary>
    /// Caps every item's durability at its effective maximum (enhancement included), so gear saved before a config
    /// lowered an item's <c>maxDurability</c> loads as full rather than above 100 %. Returns how many slots changed.
    /// </summary>
    public static int ClampDurability(ItemRules rules, InventoryContainer inventory)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(inventory);
        int clamped = 0;
        for (int i = 0; i < inventory.Capacity; i++)
        {
            ItemSlot slot = inventory.GetSlot(i);
            if (slot.IsEmpty || !rules.Items.TryGet(slot.ItemId, out ItemArchetype? def) || def.MaxDurability <= 0f)
            {
                continue;
            }

            float max = ItemEnhancementPolicy.GetEffectiveMaxDurability(rules, def, ItemEnhancementPolicy.GetUpgradeLevel(in slot));
            if (slot.Durability > max)
            {
                inventory.SetSlot(i, slot with { Durability = max });
                clamped++;
            }
        }

        return clamped;
    }

    /// <summary>Reads the record's progression (empty when unreadable).</summary>
    public static CharacterProgressionState LoadProgression(CharacterRecord character)
    {
        ArgumentNullException.ThrowIfNull(character);
        CharacterProgressionState progression = new();
        if (!CharacterProgressionBinaryCodec.TryDeserializeInto(character.ProgressionBlob, progression))
        {
            progression.Clear();
        }

        return progression;
    }
}
