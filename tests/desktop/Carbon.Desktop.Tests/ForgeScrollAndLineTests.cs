// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using System.Reflection;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The forge's protection scroll, shown odds, enchant line choice and durability-only items.</summary>
public sealed class ForgeScrollAndLineTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const int ScrollSlot = 5;

    private readonly SubstituteWorldSession _world = new();
    private readonly ForgeAnvilModalWidget _forge = new();
    private readonly SyncedItemCatalog _items = new();

    public ForgeScrollAndLineTests() => _world.Inner.Items.Returns(_items);

    public void Dispose() => ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();

    [Fact]
    public void TryResolveProtection_WhenThePickedScrollRanOut_HoldsTheAttemptUntilNoScrollIsPicked()
    {
        (EnhancementTable table, EnhancementStep step, int choice) = this.RiskySword();
        this.PickScroll(choice);
        _forge.TryResolveProtection(_world, out ushort scroll).Should().BeTrue();
        scroll.Should().Be((ushort)table.Protections[choice].ItemId);

        _world.Inventory[ScrollSlot] = ItemSlot.Empty;

        _forge.TryResolveProtection(_world, out _).Should().BeFalse("an unprotected attempt was never chosen");
        _forge.IsScrollMissing(table, step, _world.Inventory).Should().BeTrue();
        this.PickScroll(-1);
        _forge.TryResolveProtection(_world, out scroll).Should().BeTrue();
        scroll.Should().Be(0);
    }

    [Fact]
    public void Odds_AreThoseOfThePickedScrollOnlyWhileOneIsCarried()
    {
        (EnhancementTable table, EnhancementStep step, int choice) = this.RiskySword();
        _forge.Odds(table, step, _world.Inventory).Should().Be(EnhancementTable.GetOdds(step));

        this.PickScroll(choice);
        _forge.Odds(table, step, _world.Inventory).Should().Be(EnhancementTable.GetOdds(step, table.Protections[choice]))
            .And.NotBe(EnhancementTable.GetOdds(step));

        _world.Inventory[ScrollSlot] = ItemSlot.Empty;
        _forge.Odds(table, step, _world.Inventory).Should().Be(EnhancementTable.GetOdds(step));
    }

    [Fact]
    public void SelectedLine_AfterAnotherItemIsPickedOrTheWindowCloses_IsNone()
    {
        ItemEnchantments lines = new(0x0101UL, 1);
        _world.Inventory[0] = new ItemSlot(StarterGameCatalog.IronSword, 1, Enchantments: lines);
        _world.Inventory[1] = new ItemSlot(StarterGameCatalog.IronSword, 1, UpgradeLevel: 1, Enchantments: lines);
        _forge.EnchantMode = true;
        this.PickRow(0);
        this.PickLine();

        this.PickRow(1);
        _forge.Enchanting.SelectedLine.Should().Be(-1);

        this.PickLine();
        _world.Inventory[1] = ItemSlot.Empty;
        _ = _forge.ResolveTargetSlot(_world);
        _forge.Enchanting.SelectedLine.Should().Be(-1, "the item left its slot");

        this.PickRow(0);
        this.PickLine();
        _forge.Forget();
        _forge.Enchanting.SelectedLine.Should().Be(-1, "the window closed");
    }

    [Theory]
    [InlineData("brown_horse", true)]
    [InlineData("wood_boat", true)]
    [InlineData("wood_rod", true)]
    [InlineData("watering_can", true)]
    [InlineData("wood_axe", false)]
    [InlineData("stone_pickaxe", false)]
    [InlineData("wood_hammer", false)]
    [InlineData("iron_sword", false)]
    [InlineData("iron_helmet", false)]
    public void TryGetWearOnly_NamesTheItemsWhoseLevelRaisesDurabilityAlone(string code, bool wearOnly)
    {
        uint id = (uint)Enumerable.Range(1, 2000).First(i => _items.Rules.Items.TryGet((uint)i, out ItemArchetype? d) && d.Code == code);

        ItemEnhancementPolicy.TryGetWearOnly(_items.Rules, id, out _).Should().Be(wearOnly);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EnchantResult_PlaysOnTheEnchantedItemOnly(bool resultArrivesFirst)
    {
        _forge.EnchantMode = true;
        _world.Inventory[0] = new ItemSlot(StarterGameCatalog.IronSword, 1);
        _world.Inventory[1] = new ItemSlot(StarterGameCatalog.IronSword, 1, UpgradeLevel: 1);
        this.PickRow(0);
        _forge.Update(0.016f, _world);
        if (resultArrivesFirst)
        {
            this.Receive(slot: 0);
            this.ShowsAResult().Should().BeTrue();
            this.PickRow(1);
        }
        else
        {
            this.PickRow(1);
            this.Receive(slot: 0);
        }

        this.ShowsAResult().Should().BeFalse("the burst and the flash belong to the item in slot 0");
    }

    private void Receive(ushort slot)
    {
        _world.Inner.LastEnchantResult.Returns(new EnchantOutcomeView(EnchantError.None, EnchantAction.Enchant, slot, 0, 1, 1));
        _world.Inner.EnchantResultSerial.Returns(1U);
        _forge.Update(0.016f, _world);
    }

    private bool ShowsAResult() =>
        (float)typeof(EnchantingPanel).GetField("_resultTimer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_forge.Enchanting)! > 0f;

    // An iron sword at the first level that can break, one scroll that guards it in the bag.
    private (EnhancementTable Table, EnhancementStep Step, int Choice) RiskySword()
    {
        EnhancementTable table = _items.Rules.Enhancement;
        ItemSlot sword = new(StarterGameCatalog.IronSword, 1, UpgradeLevel: table.DestroyMinLevel);
        ItemEnhancementPolicy.TryGetStep(_items.Rules, in sword, out EnhancementStep? step).Should().BeTrue();
        int choice = Enumerable.Range(0, table.Protections.Length).First(i => table.Protections[i].AppliesTo(step!));
        _world.Inventory[0] = sword;
        _world.Inventory[ScrollSlot] = new ItemSlot(table.Protections[choice].ItemId, 1);
        return (table, step!, choice);
    }

    private void PickScroll(int choice)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        this.Click(ForgeAnvilLayout.GetProtectionRect(ox, oy, choice, _items.Rules.Enhancement.Protections.Length));
    }

    // Clicks gear rows until the one of the slot is chosen.
    private void PickRow(int slot)
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        for (int row = 0; row < ForgeAnvilLayout.MaxVisibleGearRows && _forge.ResolveTargetSlot(_world) != slot; row++)
        {
            this.Click(ForgeAnvilLayout.GetGearRowRect(ox, oy, row));
        }

        _forge.ResolveTargetSlot(_world).Should().Be(slot);
    }

    private void PickLine()
    {
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        RectangleF line = EnchantingLayout.LineRect(ox, oy, 0);
        _ = _forge.TryHandleEnchantClick(Centre(line), _world, Width, Height, out _);
        _forge.Enchanting.SelectedLine.Should().Be(0);
    }

    private void Click(RectangleF rect) => _ = _forge.TrySelectGearAt(Centre(rect), _world, Width, Height);

    private static Vector2 Centre(RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
}
