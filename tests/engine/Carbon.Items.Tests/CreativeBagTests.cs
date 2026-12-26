// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Creative;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>The hands of Creative Mode on the inventory (ADR-078).</summary>
public sealed class CreativeBagTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();

    private static uint Wood => s_rules.ItemCatalog.ResolveId("wood_log");

    private static uint Pick => s_rules.ItemCatalog.ResolveId("stone_pickaxe");

    private static int WoodStack => s_rules.GetMaxStackSize(Wood);

    [Fact]
    public void Clear_EmptiesTheBagSlotsOnly()
    {
        ItemSlot[] slots = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
        Array.Fill(slots, new ItemSlot(Wood, 1));
        InventoryDraft draft = InventoryDraft.Begin(slots, new ItemSlot[slots.Length]);

        CreativeBag.Clear(in draft);

        for (int i = 0; i < slots.Length; i++)
        {
            draft.Slots[i].IsEmpty.Should().Be(i < PlayerInventoryLayout.BagLimit);
        }
    }

    [Theory]
    [InlineData(5, 5)]
    [InlineData(-1, 1)]
    [InlineData(100000, int.MaxValue)]
    public void TrySetSlot_PutsAFreshStackCutToOneStack(int asked, int largest)
    {
        InventoryDraft draft = Empty();

        CreativeBag.TrySetSlot(s_rules, in draft, 12, Wood, asked).Should().BeTrue();

        draft.Slots[12].Should().Be(s_rules.FreshStack(Wood, Math.Min(largest, WoodStack)));
    }

    [Theory]
    [InlineData(0U, 1)]
    [InlineData(1U, 0)]
    public void TrySetSlot_WithoutItemOrQuantity_EmptiesTheSlot(uint itemId, int quantity)
    {
        InventoryDraft draft = Empty();
        draft.Set(3, new ItemSlot(Wood, 2));

        CreativeBag.TrySetSlot(s_rules, in draft, 3, itemId, quantity).Should().BeTrue();

        draft.Slots[3].Should().Be(ItemSlot.Empty);
    }

    [Theory]
    [InlineData(-1, "wood_log")]
    [InlineData(PlayerInventoryLayout.TotalCapacity, "wood_log")]
    [InlineData(PlayerInventoryLayout.HeadSlot, "wood_log")]
    [InlineData(0, "unknown")]
    public void TrySetSlot_ThatCannotBe_IsRefused(int slot, string item)
    {
        InventoryDraft draft = Empty();
        uint itemId = item == "unknown" ? 60000U : s_rules.ItemCatalog.ResolveId(item);

        CreativeBag.TrySetSlot(s_rules, in draft, slot, itemId, 1).Should().BeFalse();

        draft.FreeSlots.Should().Be(PlayerInventoryLayout.TotalCapacity);
    }

    [Theory]
    [InlineData(0U)]
    [InlineData(60000U)]
    public void TryAdd_OfNoKnownItem_IsRefused(uint itemId)
    {
        InventoryDraft draft = Empty();

        CreativeBag.TryAdd(s_rules, in draft, itemId, 1).Should().Be(CreativeAdd.UnknownItem);

        draft.FreeSlots.Should().Be(PlayerInventoryLayout.TotalCapacity);
    }

    [Fact]
    public void TryAdd_FillsPlainStacksFirst_AndNeverAnUpgradedOne()
    {
        InventoryDraft draft = Empty();
        ItemSlot upgraded = new(Wood, 1, UpgradeLevel: 1);
        draft.Set(0, in upgraded);
        draft.Set(2, new ItemSlot(Wood, WoodStack - 3));

        CreativeBag.TryAdd(s_rules, in draft, Wood, 5).Should().Be(CreativeAdd.Added);

        draft.Slots[0].Should().Be(upgraded);
        draft.Slots[1].Should().Be(new ItemSlot(Wood, 2));
        draft.Slots[2].Should().Be(new ItemSlot(Wood, WoodStack));
    }

    [Fact]
    public void TryAdd_WithAFullBag_PutsNothingIntoWornSlots()
    {
        InventoryDraft draft = Empty();
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            draft.Set(i, s_rules.FreshStack(Pick, 1));
        }

        CreativeBag.TryAdd(s_rules, in draft, Wood, 5).Should().Be(CreativeAdd.NoRoom);

        draft.Count(Wood).Should().Be(0);
    }

    [Fact]
    public void TryAdd_OfWhichOnlyAPartFits_PutsThatPartIn()
    {
        InventoryDraft draft = Empty();
        for (int i = 1; i < PlayerInventoryLayout.BagLimit; i++)
        {
            draft.Set(i, s_rules.FreshStack(Pick, 1));
        }

        draft.Set(0, new ItemSlot(Wood, WoodStack - 3));

        CreativeBag.TryAdd(s_rules, in draft, Wood, 5).Should().Be(CreativeAdd.Added);

        draft.Slots[0].Should().Be(new ItemSlot(Wood, WoodStack));
        draft.Count(Wood).Should().Be(WoodStack);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(100000, int.MaxValue)]
    public void TryAdd_ClampsToBetweenOneAndOneStack(int asked, int largest)
    {
        InventoryDraft draft = Empty();

        CreativeBag.TryAdd(s_rules, in draft, Wood, asked).Should().Be(CreativeAdd.Added);

        draft.Count(Wood).Should().Be(Math.Min(largest, WoodStack));
    }

    private static InventoryDraft Empty() =>
        InventoryDraft.Begin(new ItemSlot[PlayerInventoryLayout.TotalCapacity], new ItemSlot[PlayerInventoryLayout.TotalCapacity]);
}
