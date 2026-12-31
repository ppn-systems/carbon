// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Adventures.Fishing.S2C;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Economy.Storage;
using Carbon.Desktop.Hud.Windows.Stations;
using Carbon.Desktop.Networking.Player.Activities;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Economy.Vault;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Testing;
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
        (offered.Quantity - StackTransfer.PutInBag(pocket, in offered, 0, max)).Should().Be(named, name);

        foreach (int vaultSlot in (int[])[0, StackTransfer.AnySlot])
        {
            InventoryContainer source = Bag(offered);
            ItemSlot[] rooms = [slot];
            GuildVaultRules.Deposit(source, rooms, 1, 0, vaultSlot, 0, max).Quantity.Should().Be(vault, name);
        }
    }

    // Whether the client thinks one more goes in, asked of each of its windows and lines. drop: a ground drop; bulk: "take all";
    // quickMove: a bag slot to the backpack; furnaceTake: out of a furnace; catch: a fish just caught; notice: the pickup
    // warning, which knows the item by the session's catalog. A furnace and a fishing line offer plain units only.
    [Theory]
    [InlineData("empty slot", 0u, 0, 0, Wood, 0, true, true, true, true, true, true)]
    [InlineData("same item", Wood, 90, 0, Wood, 0, true, true, true, true, true, true)]
    [InlineData("other item", Stone, 10, 0, Wood, 0, false, false, false, false, false, false)]
    [InlineData("full stack", Wood, 99, 0, Wood, 0, false, false, false, false, false, false)]
    [InlineData("item that does not stack", Sword, 1, 0, Sword, 0, false, false, false, false, false, false)]
    [InlineData("upgraded onto plain", Wood, 10, 0, Wood, 1, false, false, false, true, true, false)]
    [InlineData("plain onto upgraded", Wood, 10, 1, Wood, 0, false, false, false, false, false, false)]
    [InlineData("unknown item", Unknown, 90, 0, Unknown, 0, true, true, true, true, true, true)]
    public void OneMoreFits_AsTheClientAsks(
        string name, uint held, int heldCount, byte heldUpgrade, uint item, byte upgrade,
        bool drop, bool bulk, bool quickMove, bool furnaceTake, bool caught, bool notice)
    {
        ItemSlot slot = Of(held, heldCount, heldUpgrade);
        ItemSlot offered = Of(item, 1, upgrade);
        int max = s_rules.GetMaxStackSize(item);
        RemoteEntityView loot = default(RemoteEntityView) with { NetworkId = 1, ArchetypeId = (ushort)item, WeaponUpgradeLevel = upgrade };

        LootRoom.Fits([slot], max, in loot).Should().Be(drop, name);
        TakesAll(slot, offered).Should().Be(bulk, name);
        (FurnaceGestures.TakeRefusal([slot], (ushort)item, max) is null).Should().Be(furnaceTake, name);
        CatchFits(slot, (ushort)item).Should().Be(caught, name);
        PickupIsQuiet(slot, loot).Should().Be(notice, name);

        // A hotbar slot goes to the backpack: its first slot is the one asked about, the rest hold something else.
        InventoryContainer full = FullBagBut(PlayerInventoryLayout.BackpackStart, slot);
        full.SetSlot(0, offered);
        int target = InventoryActionPolicy.FindQuickMoveTargetSlot(Synced().Rules, full.Slots, 0);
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

        InventorySlotRules.TrySplitStack(s_rules, two, 0, 1, quantity).Should().Be(split, name);

        two.GetSlot(0).Quantity.Should().Be(split ? 10 - quantity : 10, name);
        two.GetSlot(1).Quantity.Should().Be(split ? heldCount + quantity : heldCount, name);
    }

    // A bag with one slot that may take something; the others hold another item.
    private static InventoryContainer FullBagBut(int open, ItemSlot slot)
    {
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            bag.SetSlot(i, Of(CopperOre, 1));
        }

        bag.SetSlot(open, slot);
        return bag;
    }

    private static bool TakesAll(ItemSlot slot, ItemSlot offered)
    {
        ChestBulkTransfer bulk = new(new ManualClock());
        bulk.Start(ChestBulkKind.TakeAll);
        return bulk.Step(new ChestView(0, 0, 1, [offered]), FullBagBut(3, slot).Slots, new SilentChest(), s_rules) is null;
    }

    private static bool CatchFits(ItemSlot slot, ushort fishId)
    {
        ItemSlot[] bag = FullBagBut(3, slot).Slots.ToArray();
        List<string> said = [];
        FishingSession fishing = new(
            (_, _) => Task.FromResult(OpStatus.Ok), () => Task.FromResult(OpStatus.Ok), (_, _, _) => Task.FromResult(OpStatus.Ok), said.Add, () => bag, s_rules.GetMaxStackSize);
        foreach (FishingPhase phase in (FishingPhase[])[FishingPhase.Waiting, FishingPhase.Bite, FishingPhase.Caught])
        {
            using FishingChangedEvent status = new() { Phase = phase, ItemId = fishId };
            fishing.OnStatus(status);
        }

        return said.Count == 0;
    }

    private static bool PickupIsQuiet(ItemSlot slot, RemoteEntityView loot)
    {
        List<HudNotice> said = [];
        RefusalNotices notices = new(said.Add, () => 100_000);
        notices.CheckPickup([loot], loot.NetworkId, FullBagBut(3, slot), Synced());
        return said.Count == 0;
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

    private sealed class SilentChest : IChestSession
    {
        public ChestView? Active => null;

        public bool TryOpen(int tileX, int tileY) => true;

        public bool TryPut(byte chestSlot, ushort bagSlot, ushort quantity, ushort expectedItemId) => true;

        public bool TryTake(byte chestSlot, ushort bagSlot, ushort quantity, ushort expectedItemId) => true;

        public void Close()
        {
        }
    }
}
