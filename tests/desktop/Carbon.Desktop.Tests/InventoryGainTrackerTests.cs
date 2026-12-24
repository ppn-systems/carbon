// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Player;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Only a net gain of what the player carries is announced.</summary>
public sealed class InventoryGainTrackerTests
{
    private static readonly Vector2 s_player = new(100f, 200f);
    private static readonly (SyncedItemCatalog Items, SyncedFoodCatalog Foods) s_catalogs = Load();
    private readonly InventoryContainer _inventory = new(PlayerInventoryLayout.TotalCapacity);
    private readonly InventoryGainTracker _tracker = new();
    private readonly List<CombatFeedbackEvent> _combat = [];
    private readonly List<HudNotice> _hud = [];

    [Fact]
    public void Step_AfterMoveSwapSplitAndEquip_SaysNothing()
    {
        this.Push(0, "raw_meat", 5);
        this.Push(1, "copper_ore", 2);
        this.Push(2, "leather_cap", 1);
        _tracker.Rebase(_inventory);

        this.Push(0, "copper_ore", 2); // swap
        this.Push(1, "raw_meat", 5);
        this.Push(3, "raw_meat", 2); // split
        this.Push(1, "raw_meat", 3);
        this.Push(2, null, 0); // equip
        this.Push(PlayerInventoryLayout.HeadSlot, "leather_cap", 1);
        this.Settle();

        _hud.Should().BeEmpty();
        _combat.Should().BeEmpty();
    }

    [Fact]
    public void Step_AfterAPickup_AnnouncesTheNetGainOnce()
    {
        this.Push(0, "copper_ore", 2);
        _tracker.Rebase(_inventory);

        this.Push(0, "copper_ore", 4);
        this.Push(1, "copper_ore", 3);
        _tracker.Step(InventoryGainTracker.QuietSeconds / 2f, _inventory, s_catalogs.Items, s_catalogs.Foods, s_player, _combat, _hud);
        _hud.Should().BeEmpty("the pushes of one action have not settled");
        this.Settle();

        string expected = "+5 " + Name("copper_ore");
        _hud.Should().Equal(HudNotice.Success(expected));
        _combat.Should().ContainSingle().Which.WorldPosition.Should().Be(s_player + new Vector2(0f, -12f));

        this.Settle();
        _hud.Should().ContainSingle("the gain is not repeated");
    }

    [Fact]
    public void Step_WhenFoodSpoils_WarnsWhichFoodAndShowsNoGain()
    {
        this.Push(0, "raw_meat", 4);
        _tracker.Rebase(_inventory);

        this.Push(0, "rotten_food", 4);
        this.Settle();

        _hud.Should().Equal(HudNotice.Warning(GameText.Format("inventory.spoiled", new TextArg("item", Name("raw_meat")))));
        _combat.Should().BeEmpty();
    }

    [Fact]
    public void Step_WhenTheForgeRaisesALevel_ShowsTheForgeLine()
    {
        this.Push(0, "wood_sword", 1);
        _tracker.Rebase(_inventory);

        this.Push(0, "wood_sword", 1, level: 1);
        this.Settle();

        string expected = GameText.Format("hud.item_forged", new TextArg("level", 1), new TextArg("item", Name("wood_sword")));
        _hud.Should().Equal(HudNotice.Success(expected));
        _combat.Should().ContainSingle().Which.IsCritical.Should().BeTrue();
    }

    [Theory]
    [InlineData(2, 1)] // a failed attempt that lowers the level
    [InlineData(2, 2)] // two swords of different levels swapped
    public void Step_WithoutARise_SaysNothing(byte before, byte after)
    {
        this.Push(0, "wood_sword", 1, level: before);
        this.Push(1, "wood_sword", 1);
        _tracker.Rebase(_inventory);

        this.Push(0, "wood_sword", 1);
        this.Push(1, "wood_sword", 1, level: after);
        this.Settle();

        _hud.Should().BeEmpty();
    }

    [Fact]
    public void Apply_WearAlone_IsNotACountChange()
    {
        this.Push(0, "wood_sword", 1);

        this.Push(0, "wood_sword", 1, durability: 0.5f).Should().BeFalse();
        this.Push(0, "wood_sword", 1, level: 1).Should().BeTrue();
        this.Push((ushort)_inventory.Capacity, "wood_sword", 1).Should().BeFalse("the slot is out of range");
    }

    private static string Name(string code) => s_catalogs.Items.GetDisplayName(Id(code));

    private static ushort Id(string code) => (ushort)s_catalogs.Items.Rules.ItemCatalog.ResolveId(code);

    private void Settle() =>
        _tracker.Step(1f, _inventory, s_catalogs.Items, s_catalogs.Foods, s_player, _combat, _hud);

    private bool Push(ushort slot, string? code, int count, byte level = 0, float durability = 1f)
    {
        using InventorySlotChanged pkt = new()
        {
            SlotIndex = slot,
            ItemId = code is null ? (ushort)0 : Id(code),
            Count = count,
            Durability = durability,
            UpgradeLevel = level,
        };
        bool changed = InventorySlotApplier.Apply(pkt, _inventory);
        if (changed)
        {
            _tracker.Touch();
        }

        return changed;
    }

    private static (SyncedItemCatalog, SyncedFoodCatalog) Load()
    {
        List<ConfigCatalogEntry> entries = [];
        foreach (string name in (string[])["items", "recipes", "enhancement", "repair", "food", "needs"])
        {
            byte[] utf8 = File.ReadAllBytes(RepositoryPaths.ConfigFile(name + ".json"));
            entries.Add(new ConfigCatalogEntry(name, ConfigContentHash.Compute(utf8), 1, utf8));
        }

        ConfigCatalog catalog = new(1, entries);
        SyncedItemCatalog items = new();
        SyncedFoodCatalog foods = new();
        items.Apply(catalog).Should().BeTrue();
        foods.Apply(catalog).Should().BeTrue();
        return (items, foods);
    }
}
