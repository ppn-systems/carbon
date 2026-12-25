// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Gameplay.Smelting;
using Carbon.Desktop.Gameplay.Storage;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Economy.Vault;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;
using static Carbon.Desktop.Tests.Storage.SlotCase;

namespace Carbon.Desktop.Tests.Storage;

/// <summary>
/// How much of a stack one slot takes, asked of every place that answers it, server and client, with the same cases. Where
/// two answer differently the row shows it.
/// </summary>
public sealed class StackRoomTableTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();

    // The units that go into one slot that holds (held, heldCount), offered (item, count) at an upgrade level.
    // bag: PlayerInventoryLayout; draft: InventoryDraft; container: InventoryContainer.TryAdd;
    // named: into a named bag slot first; vault: into the guild vault.
    [Theory]
    [InlineData("empty slot", 0u, 0, Wood, 10, 0, 10, 10, 10, 10, 10)]
    [InlineData("same item", Wood, 90, Wood, 5, 0, 5, 5, 5, 5, 5)]
    [InlineData("other item", Stone, 10, Wood, 5, 0, 0, 0, 0, 0, 0)]
    [InlineData("full stack", Wood, 99, Wood, 5, 0, 0, 0, 0, 0, 0)]
    [InlineData("item that does not stack", Sword, 1, Sword, 1, 0, 0, 0, 0, 0, 0)]
    [InlineData("item that does not stack, empty slot", 0u, 0, Sword, 1, 0, 1, 1, 1, 1, 1)]
    [InlineData("upgraded onto plain", Wood, 10, Wood, 5, 1, 0, 0, 0, 0, 0)]
    [InlineData("upgraded, empty slot", 0u, 0, Wood, 5, 1, 1, 1, 1, 5, 5)]
    [InlineData("unknown item", Unknown, 90, Unknown, 20, 0, 9, 9, 9, 9, 9)]
    [InlineData("quantity zero", 0u, 0, Wood, 0, 0, 0, 0, 0, 0, 0)]
    [InlineData("quantity too large", 0u, 0, Wood, 500, 0, 99, 99, 99, 99, 99)]
    [InlineData("quantity too large, part stack", Wood, 90, Wood, 500, 0, 9, 9, 9, 9, 9)]
    public void UnitsTaken_OneSlot_AreTheSameWhereTheRuleIsTheSame(
        string name, uint held, int heldCount, uint item, int count, byte upgrade, int bag, int draft, int container, int named, int vault)
    {
        ItemSlot slot = Of(held, heldCount);
        ItemSlot offered = Of(item, count, upgrade);
        int max = s_rules.GetMaxStackSize(item);

        InventoryContainer one = Bag(slot);
        (offered.Quantity - PlayerInventoryLayout.TryAddBagItem(one, in offered, max)).Should().Be(bag, name);

        Span<ItemSlot> buffer = stackalloc ItemSlot[1];
        InventoryDraft staged = InventoryDraft.Begin([slot], buffer);
        (offered.Quantity - staged.Add(in offered, max)).Should().Be(draft, name);

        InventoryContainer whole = Bag(slot);
        (offered.Quantity - whole.TryAdd(in offered, max)).Should().Be(container, name);

        InventoryContainer pocket = Bag(slot);
        (offered.Quantity - GuildVaultRules.PutInBag(pocket, in offered, 0, max)).Should().Be(named, name);

        foreach (int vaultSlot in (int[])[0, GuildVaultRules.AnySlot])
        {
            InventoryContainer source = Bag(offered);
            ItemSlot[] rooms = [slot];
            GuildVaultRules.Deposit(source, rooms, 1, 0, vaultSlot, 0, max).Quantity.Should().Be(vault, name);
        }
    }

    // Whether the client thinks one more goes in: a ground drop, a bulk transfer, a quick move, a furnace take.
    [Theory]
    [InlineData("empty slot", 0u, 0, Wood, 0, true, true, true, true)]
    [InlineData("same item", Wood, 90, Wood, 0, true, true, true, true)]
    [InlineData("other item", Stone, 10, Wood, 0, false, false, false, false)]
    [InlineData("full stack", Wood, 99, Wood, 0, false, false, false, false)]
    [InlineData("item that does not stack", Sword, 1, Sword, 0, false, false, false, false)]
    [InlineData("upgraded onto plain", Wood, 10, Wood, 1, false, false, false, true)]
    [InlineData("unknown item", Unknown, 90, Unknown, 0, true, true, false, true)]
    public void OneMoreFits_AsTheClientAsks(
        string name, uint held, int heldCount, uint item, byte upgrade, bool drop, bool bulk, bool quickMove, bool furnaceTake)
    {
        ItemSlot slot = Of(held, heldCount);
        ItemSlot offered = Of(item, 1, upgrade);
        int max = s_rules.GetMaxStackSize(item);
        RemoteEntityView loot = default(RemoteEntityView) with { ArchetypeId = (ushort)item, WeaponUpgradeLevel = upgrade };

        LootRoom.Fits([slot], max, in loot).Should().Be(drop, name);
        ChestBulkTransfer.HasRoom([slot], in offered, s_rules).Should().Be(bulk, name);
        (FurnaceInteraction.TakeRefusal([slot], (ushort)item, max) is null).Should().Be(furnaceTake, name);

        // A hotbar slot goes to the backpack: its first slot is the one asked about, the rest hold something else.
        InventoryContainer full = new(PlayerInventoryLayout.TotalCapacity);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            full.SetSlot(i, Of(SlotCase.CopperOre, 1));
        }

        full.SetSlot(0, offered);
        full.SetSlot(PlayerInventoryLayout.BackpackStart, slot);
        int target = InventorySession.ResolveQuickMoveTargetSlot(full, Synced(), 0, in offered);
        if (item != Sword)
        {
            (target == PlayerInventoryLayout.BackpackStart).Should().Be(quickMove, name);
        }
    }

    // A move or a split between two bag slots: what the two slots hold afterwards.
    [Theory]
    [InlineData("empty slot", 0u, 0, 10, 0, 10)]
    [InlineData("same item", Wood, 90, 10, 1, 99)]
    [InlineData("full stack swaps", Wood, 99, 10, 99, 10)]
    [InlineData("other item swaps", Stone, 3, 10, 3, 10)]
    public void Move_WoodOntoASlot_MergesWhatFitsElseSwaps(string name, uint held, int heldCount, int count, int left, int there)
    {
        InventoryContainer two = new(2);
        two.SetSlot(0, Of(Wood, count));
        two.SetSlot(1, Of(held, heldCount));

        two.TryMoveOrSwap(0, 1, s_rules.GetMaxStackSize(Wood)).Should().BeTrue(name);

        two.GetSlot(0).Quantity.Should().Be(left, name);
        two.GetSlot(1).Quantity.Should().Be(there, name);
    }

    [Theory]
    [InlineData("empty slot", 0u, 0, 5, true)]
    [InlineData("same item with room", Wood, 94, 5, true)]
    [InlineData("same item without room for all", Wood, 95, 5, false)]
    [InlineData("other item", Stone, 1, 5, false)]
    [InlineData("quantity zero", 0u, 0, 0, false)]
    [InlineData("quantity too large", 0u, 0, 10, false)]
    public void Split_AllOfTheUnitsFitOrNothingChanges(string name, uint held, int heldCount, int quantity, bool split)
    {
        InventoryContainer two = new(2);
        two.SetSlot(0, Of(Wood, 10));
        two.SetSlot(1, Of(held, heldCount));

        PlayerInventoryLayout.TrySplitStack(s_rules, two, 0, 1, quantity).Should().Be(split, name);

        two.GetSlot(0).Quantity.Should().Be(split ? 10 - quantity : 10, name);
        two.GetSlot(1).Quantity.Should().Be(split ? heldCount + quantity : heldCount, name);
    }

    private static SyncedItemCatalog Synced()
    {
        SyncedItemCatalog items = new();
        items.Apply(ShippedConfig.Catalog("items", "recipes", "enhancement", "repair")).Should().BeTrue();
        return items;
    }

    private static InventoryContainer Bag(ItemSlot slot)
    {
        InventoryContainer bag = new(1);
        bag.SetSlot(0, slot);
        return bag;
    }
}
