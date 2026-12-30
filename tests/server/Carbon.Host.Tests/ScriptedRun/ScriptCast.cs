// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Abstractions.Persistence;
using Carbon.Contracts.Common.Characters;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using Carbon.Testing;

namespace Carbon.Host.Tests.ScriptedRun;

/// <summary>The characters of one scene. Their ids follow from the scene and the order they are made in.</summary>
internal sealed class ScriptCast(ManualClock clock, GameEconomy economy, int scene)
{
    private int _made;

    public uint Id(string code) => economy.ItemRules.ItemCatalog.ResolveId(code);

    /// <summary>A new stack with the full durability of its item.</summary>
    public ItemSlot Item(string code, int count = 1)
    {
        uint id = this.Id(code);
        float durability = economy.ItemRules.Items.TryGet(id, out ItemArchetype? def) ? def.MaxDurability : 0f;
        return new ItemSlot(id, (ushort)count, Durability: durability);
    }

    public CharacterRecord Character(string name, string worldId, Vector2 at, long gold, params (int Slot, ItemSlot Item)[] items)
    {
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        foreach ((int slot, ItemSlot item) in items)
        {
            bag.SetSlot(slot, in item);
        }

        _made++;
        return new CharacterRecord(
            new Guid($"00000000-0000-0000-{scene:D4}-{_made:D12}"), new Guid($"00000000-0000-0001-{scene:D4}-{_made:D12}"), name,
            Power: 500UL, Look: default, PositionX: at.X, PositionY: at.Y, CurrentHealth: 100f, MaxHealth: 100f, SelectedHotbarSlot: 0,
            InventoryBlob: InventoryBinaryCodec.Serialize(bag), UpdatedAtUtc: clock.Now, Flags: CharacterTraits.StarterLoadoutGranted,
            WorldId: worldId, Gold: gold);
    }
}
