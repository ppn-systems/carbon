// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Items.S2C;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Networking.Player;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;
using Carbon.Items.Enhancement;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Configuration.Synced;

namespace Carbon.Desktop.Tests;

/// <summary>Characterizes the <c>InventorySlotChanged</c> handling that used to live in <c>MultiplayerSession.Packets</c>.</summary>
public sealed class InventorySlotApplierTests
{
    private const ushort ItemId = 1;
    private static readonly Vector2 s_player = new(100f, 200f);
    private readonly InventoryContainer _inventory = new(PlayerInventoryLayout.TotalCapacity);
    private readonly SyncedItemCatalog _items = new();
    private readonly List<CombatFeedbackEvent> _combat = [];
    private readonly List<HudNotice> _hud = [];

    [Fact]
    public void Apply_BeforeInventoryLoaded_WritesSlotWithoutFeedback()
    {
        this.Apply(3, ItemId, 5, loaded: false);

        _inventory.GetSlot(3).ItemId.Should().Be(ItemId);
        _inventory.GetSlot(3).Quantity.Should().Be(5);
        _combat.Should().BeEmpty("the initial sync is not a gain");
        _hud.Should().BeEmpty();
    }

    [Fact]
    public void Apply_GainOnSameItem_PopsTheDifferenceAboveThePlayer()
    {
        this.Apply(3, ItemId, 2, loaded: true);
        _combat.Clear();
        _hud.Clear();

        this.Apply(3, ItemId, 5, loaded: true);

        string expected = "+3 " + _items.GetDisplayName(ItemId);
        _hud.Select(n => n.Text).Should().Equal(expected);
        _combat.Should().ContainSingle();
        _combat[0].Label.Should().Be(expected);
        _combat[0].WorldPosition.Should().Be(s_player + new Vector2(0f, -12f));
        _combat[0].IsHeal.Should().BeTrue();
        _combat[0].IsCritical.Should().BeFalse();
    }

    [Fact]
    public void Apply_NewItemInAnEmptySlot_PopsTheWholeStack()
    {
        this.Apply(3, ItemId, 5, loaded: true);

        _hud.Select(n => n.Text).Should().Equal("+5 " + _items.GetDisplayName(ItemId));
        _hud[0].Tone.Should().Be(NoticeTone.Success, "a pickup is good news");
        _combat.Should().ContainSingle().Which.Amount.Should().Be(5f);
    }

    [Fact]
    public void Apply_QuantityDrops_IsQuiet()
    {
        this.Apply(3, ItemId, 5, loaded: false);

        this.Apply(3, ItemId, 4, loaded: true);

        _inventory.GetSlot(3).Quantity.Should().Be(4);
        _hud.Should().BeEmpty();
        _combat.Should().BeEmpty();
    }

    [Fact]
    public void Apply_UpgradeLevelRises_ShowsTheForgeMessageInsteadOfAGain()
    {
        this.Apply(3, ItemId, 1, loaded: false);

        this.Apply(3, ItemId, 4, loaded: true, upgradeLevel: 2);

        ItemEnhancementPolicy.GetUpgradeLevel(_inventory.GetSlot(3)).Should().Be(2);
        _hud.Should().ContainSingle();
        _combat.Should().ContainSingle();
        _combat[0].WorldPosition.Should().Be(s_player + new Vector2(0f, -14f));
        _combat[0].IsCritical.Should().BeTrue();
        _combat[0].Label.Should().Be(_hud[0].Text);
    }

    [Fact]
    public void Apply_EmptyPush_ClearsTheSlot()
    {
        this.Apply(3, ItemId, 5, loaded: false);

        this.Apply(3, 0, 0, loaded: true);

        _inventory.GetSlot(3).IsEmpty.Should().BeTrue();
        _hud.Should().BeEmpty();
    }

    [Fact]
    public void Apply_SlotOutOfRange_IsIgnored()
    {
        this.Apply((ushort)_inventory.Capacity, ItemId, 5, loaded: true);

        _hud.Should().BeEmpty();
        _combat.Should().BeEmpty();
    }

    private void Apply(ushort slot, ushort itemId, int count, bool loaded, byte upgradeLevel = 0)
    {
        using InventorySlotChanged pkt = new()
        {
            SlotIndex = slot,
            ItemId = itemId,
            Count = count,
            Durability = 1f,
            UpgradeLevel = upgradeLevel,
        };
        InventorySlotApplier.Apply(pkt, _inventory, loaded, _items, s_player, _combat, _hud);
    }
}
