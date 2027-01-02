// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.Events;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Core.Transport;
using Carbon.App.Networking.Player.Inventory;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Items.Inventory.S2C;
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
    private readonly InventoryBag _bag = new(new ReplicatedWorld());
    private readonly SessionFeedback _feedback = new(new Lock());
    private readonly InventoryGainTracker _tracker;
    private readonly List<CombatFeedbackEvent> _combat;
    private readonly List<HudNotice> _hud;

    public InventoryGainTrackerTests()
    {
        _tracker = new InventoryGainTracker(_bag, s_catalogs.Items, s_catalogs.Foods, static () => s_player, _feedback);
        _combat = _feedback.Combat;
        _hud = _feedback.Notices;
    }

    [Fact]
    public void Step_AfterMoveSwapSplitAndEquip_SaysNothing()
    {
        this.Push(0, "raw_meat", 5);
        this.Push(1, "copper_ore", 2);
        this.Push(2, "leather_cap", 1);
        _tracker.RebaseLocked();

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
        _tracker.RebaseLocked();

        this.Push(0, "copper_ore", 4);
        this.Push(1, "copper_ore", 3);
        _tracker.StepLocked(InventoryGainTracker.QuietSeconds / 2f);
        _hud.Should().BeEmpty("the pushes of one action have not settled");
        this.Settle();

        string expected = "+5 " + Name("copper_ore");
        _hud.Should().Equal(HudNotice.Success(expected));
        _combat.Should().ContainSingle().Which.WorldPosition.Should().Be(s_player + new Vector2(0f, -12f));

        this.Settle();
        _hud.Should().ContainSingle("the gain is not repeated");
    }

    [Fact]
    public void Step_AfterABag_SaysNothingOfWhatTheRevealShows()
    {
        this.Push(0, "copper_ore", 2);
        _tracker.RebaseLocked();

        _tracker.NoteRevealedLocked(Id("copper_ore"), 3);
        this.Push(0, "copper_ore", 5);
        this.Settle();

        _hud.Should().BeEmpty();
        _combat.Should().BeEmpty();

        this.Push(0, "copper_ore", 6);
        this.Settle();
        _hud.Should().ContainSingle("the next gain is told as usual");
    }

    [Fact]
    public void Step_WhenFoodSpoils_WarnsWhichFoodAndShowsNoGain()
    {
        this.Push(0, "raw_meat", 4);
        _tracker.RebaseLocked();

        this.Push(0, "rotten_food", 4);
        this.Settle();

        _hud.Should().Equal(HudNotice.Warning(GameText.Format("inventory.spoiled", new TextArg("item", Name("raw_meat")))));
        _combat.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0, 1)] // a level won
    [InlineData(8, 6)] // a series that dropped two
    [InlineData(1, 0)]
    public void Step_AfterAForgeReply_TheMovedPieceIsNoGain(byte before, byte after)
    {
        this.Push(0, "wood_sword", 1, level: before);
        _tracker.RebaseLocked();

        _tracker.NoteForgeLocked(Id("wood_sword"), before, after);
        this.Push(0, "wood_sword", 1, level: after);
        this.Settle();

        _hud.Should().BeEmpty();
        _combat.Should().BeEmpty();
    }

    [Theory]
    [InlineData(2, 1)] // a failed attempt that lowers the level
    [InlineData(2, 2)] // two swords of different levels swapped
    public void Step_WithoutARise_SaysNothing(byte before, byte after)
    {
        this.Push(0, "wood_sword", 1, level: before);
        this.Push(1, "wood_sword", 1);
        _tracker.RebaseLocked();

        if (after < before)
        {
            _tracker.NoteForgeLocked(Id("wood_sword"), before, after);
        }

        this.Push(0, "wood_sword", 1);
        this.Push(1, "wood_sword", 1, level: after);
        this.Settle();

        _hud.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(3, 0)]
    public void Step_ATradedPieceOfAnotherLevel_IsAnOrdinaryGain(byte given, byte taken)
    {
        this.Push(0, "wood_sword", 1, level: given);
        _tracker.RebaseLocked();

        this.Push(0, "wood_sword", 1, level: taken);
        this.Settle();

        _hud.Should().Equal(HudNotice.Success("+1 " + Name("wood_sword")));
    }

    [Fact]
    public void Step_DuringASteadyStream_AnnouncesAboutEverySecondAndAHalf()
    {
        _tracker.RebaseLocked();
        List<float> announcedAt = [];
        float time = 0f;

        // One stack every 100 ms, as a chest's "Take all" sends them.
        for (int stack = 0; stack < 54; stack++)
        {
            this.Push((ushort)(stack % 27), "copper_ore", stack + 1);
            for (int frame = 0; frame < 6; frame++)
            {
                int before = _hud.Count;
                _tracker.StepLocked(1f / 60f);
                time += 1f / 60f;
                if (_hud.Count > before)
                {
                    announcedAt.Add(time);
                }
            }
        }

        announcedAt.Should().HaveCountGreaterThan(2);
        announcedAt[0].Should().BeLessThanOrEqualTo(InventoryGainTracker.MaxWaitSeconds + 0.02f);
        for (int i = 1; i < announcedAt.Count; i++)
        {
            (announcedAt[i] - announcedAt[i - 1]).Should().BeLessThanOrEqualTo(InventoryGainTracker.MaxWaitSeconds + 0.12f);
        }
    }

    [Fact]
    public void Step_AtTheLimit_WaitsForTheRestOfTheAction()
    {
        _tracker.RebaseLocked();
        for (int i = 0; i < 12; i++)
        {
            this.Push(0, "copper_ore", i + 1);
            _tracker.StepLocked(0.1f);
        }

        _hud.Clear();

        // The second push of one action lands a frame after the first, just as the wait runs out.
        this.Push(1, "raw_meat", 2);
        _tracker.StepLocked(0.04f);
        _hud.Should().BeEmpty("the pushes of the action may not all be in");
        this.Push(2, "raw_meat", 3);
        _tracker.StepLocked(InventoryGainTracker.GapSeconds + 0.01f);

        _hud.Should().Contain(HudNotice.Success("+5 " + Name("raw_meat")));
    }

    [Fact]
    public void PutLocked_WearAlone_IsNotACountChange()
    {
        this.Push(0, "wood_sword", 1);

        this.Push(0, "wood_sword", 1, durability: 0.5f).Should().BeFalse();
        this.Push(0, "wood_sword", 1, level: 1).Should().BeTrue();
        this.Push((ushort)_bag.Container.Capacity, "wood_sword", 1).Should().BeFalse("the slot is out of range");
    }

    private static string Name(string code) => s_catalogs.Items.GetDisplayName(Id(code));

    private static ushort Id(string code) => (ushort)s_catalogs.Items.Rules.ItemCatalog.ResolveId(code);

    private void Settle() => _tracker.StepLocked(1f);

    private bool Push(ushort slot, string? code, int count, byte level = 0, float durability = 1f)
    {
        using InventorySlotChangedEvent pkt = new()
        {
            Slot = new ItemSlotWire
            {
                SlotIndex = slot,
                Stack = new ItemStackWire { ItemId = code is null ? (ushort)0 : Id(code), Quantity = count, Durability = durability, UpgradeLevel = level },
            },
        };
        ItemSlot next = pkt.Slot.ToItem();
        bool changed = _bag.PutLocked(pkt.Slot.SlotIndex, in next);
        if (changed)
        {
            _tracker.TouchLocked();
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
