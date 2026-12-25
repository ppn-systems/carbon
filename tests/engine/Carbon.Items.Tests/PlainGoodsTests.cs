// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Crafting;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>Counting and taking goods by item uses plain pieces only, whatever lies first in the bag (ADR-123 D4).</summary>
public sealed class PlainGoodsTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();
    private static readonly uint s_lantern = s_rules.ItemCatalog.ResolveId("iron_lantern");

    private static readonly ItemSlot s_plain = new(s_lantern, 1);
    private static readonly ItemSlot s_enchanted = new(s_lantern, 1, Enchantments: new ItemEnchantments(0x0101UL, 1));
    private static readonly ItemSlot s_socketed = new(s_lantern, 1, Sockets: new ItemSockets(1));

    public static TheoryData<int, int, int> Orders => new()
    {
        { 0, 1, 2 },
        { 0, 2, 1 },
        { 1, 0, 2 },
        { 1, 2, 0 },
        { 2, 0, 1 },
        { 2, 1, 0 },
    };

    public static TheoryData<string> NotPlain => new() { "forged", "enchanted", "cleansed", "socketed", "identified" };

    [Theory]
    [MemberData(nameof(Orders))]
    public void CraftingASoulLantern_UsesThePlainLantern_InAnyOrder(int first, int second, int third)
    {
        ItemSlot[] lanterns = [s_plain, s_enchanted, s_socketed];
        InventoryContainer bag = BagWithReagents();
        bag.SetSlot(0, lanterns[first]);
        bag.SetSlot(1, lanterns[second]);
        bag.SetSlot(2, lanterns[third]);

        CraftOutcome outcome = RecipeMatcher.TryCraft(bag, SoulLantern(), s_rules.ItemCatalog, CraftContext.Unrestricted);

        outcome.IsOk.Should().BeTrue();
        List<ItemSlot> left = [];
        for (int i = 0; i < bag.Capacity; i++)
        {
            if (bag.GetSlot(i).ItemId == s_lantern)
            {
                left.Add(bag.GetSlot(i));
            }
        }

        left.Should().BeEquivalentTo([s_enchanted, s_socketed]);
    }

    [Fact]
    public void CraftingASoulLantern_WithoutAPlainOne_ChangesNothing()
    {
        InventoryContainer bag = BagWithReagents();
        bag.SetSlot(0, s_enchanted);
        bag.SetSlot(1, s_socketed);
        ItemSlot[] before = bag.Slots.ToArray();

        RecipeMatcher.TryCraft(bag, SoulLantern(), s_rules.ItemCatalog, CraftContext.Unrestricted).IsOk.Should().BeFalse();

        bag.Slots.ToArray().Should().Equal(before);
    }

    [Theory]
    [MemberData(nameof(NotPlain))]
    public void APieceOfItsOwn_IsNeitherCountedNorTaken(string what)
    {
        ItemSlot special = what switch
        {
            "forged" => s_plain with { UpgradeLevel = 1 },
            "enchanted" => s_enchanted,
            "cleansed" => s_plain with { Enchantments = new ItemEnchantments(0UL, 1) },
            "socketed" => s_socketed,
            _ => s_plain with { InstanceId = 7UL },
        };
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(0, special);
        bag.SetSlot(1, s_plain);

        bag.CountItem(s_lantern).Should().Be(1);
        PlayerInventoryLayout.CountItem(bag.Slots, s_lantern).Should().Be(1);
        bag.TryRemove(s_lantern, 2).Should().Be(1);
        bag.GetSlot(0).Should().Be(special);
        bag.GetSlot(1).IsEmpty.Should().BeTrue();
    }

    private static CraftingRecipe SoulLantern()
    {
        s_rules.RecipeCatalog.TryGetByCode("craft_soul_lantern", out CraftingRecipe? recipe).Should().BeTrue();
        return recipe!;
    }

    private static InventoryContainer BagWithReagents()
    {
        InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
        bag.SetSlot(3, new ItemSlot(s_rules.ItemCatalog.ResolveId("ectoplasm"), 2));
        bag.SetSlot(4, new ItemSlot(s_rules.ItemCatalog.ResolveId("mana_crystal"), 2));
        return bag;
    }
}
