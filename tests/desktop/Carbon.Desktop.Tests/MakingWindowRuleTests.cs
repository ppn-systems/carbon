// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Hud.Crafting.Enhancing;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.Economy.Repair;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enhancement;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Rules the windows for making things share: why a button is off, one wear colour, the repair wheel.</summary>
public sealed class MakingWindowRuleTests : IDisposable
{
    private readonly SubstituteWorldSession _world = new();
    private readonly SyncedItemCatalog _items = new();

    public MakingWindowRuleTests() => _world.Inner.Items.Returns(_items);

    public void Dispose() => ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    public void ForgeButton_IsOffExactlyWhenAReasonIsGiven(bool atForge, bool rich, bool stocked)
    {
        EnhanceTab tab = new ForgeAnvilModalWidget(_world, _world, new ItemCardFactory(_world, _world)).Enhance;
        _world.Inventory[0] = new ItemSlot(StarterGameCatalog.IronSword, 1);
        ItemEnhancementRules.TryGetStep(_items.Rules, in _world.Inventory[0], out EnhancementStep? step).Should().BeTrue();
        if (stocked)
        {
            for (int i = 0; i < step!.Materials.Length; i++)
            {
                _world.Inventory[i + 1] = new ItemSlot(step.Materials[i].ItemId, (ushort)step.Materials[i].Quantity);
            }
        }

        _world.Inner.IsNearForgeStation().Returns(atForge);
        _world.Inner.LocalPlayerGold.Returns(rich ? 1_000_000_000L : 0L);

        ForgeContext context = new(_items.Rules, _world.Inventory, 0, 0f, 0f, 0d);
        bool enabled = tab.CanForge(in context);

        (tab.Plan(in context).Reason is null).Should().Be(enabled);
        enabled.Should().Be(atForge && rich && stocked);
    }

    [Theory]
    [InlineData(0.1f)]
    [InlineData(0.4f)]
    [InlineData(0.9f)]
    public void Wear_OfACellAndOfARepairGauge_HasOneColourForOneShare(float share)
    {
        ItemSlot sword = new(StarterGameCatalog.IronSword, 1);
        _items.Rules.Items.TryGet(sword.ItemId, out ItemArchetype? archetype).Should().BeTrue();
        float max = ItemEnhancementRules.GetEffectiveMaxDurability(_items.Rules, archetype!, 0);

        ItemWear? wear = ItemWear.Of(_items.Rules, sword with { Durability = max * share });

        wear.Should().NotBeNull();
        wear!.Value.Color.Should().Be(ItemWear.ColorOf(_items.Rules.Repair, share));
    }

    [Fact]
    public void RepairWheel_DownThenUp_ReturnsToTheFirstRow()
    {
        RepairWindowState window = new();
        uint sword = _items.Rules.ItemCatalog.ResolveId("iron_sword");
        for (int i = 0; i < RepairLayout.MaxRows + 2; i++)
        {
            _world.Inventory[9 + i] = new ItemSlot(sword, 1, InstanceId: (ulong)(i + 1), Durability: 20f);
        }

        window.Begin(RepairVenue.Station);
        (float x, float y) = RepairLayout.Origin(1280, 720);
        _ = window.HandleClick(RepairLayout.ItemRowRect(x, y, 0).Center, _world, 1280, 720);

        window.Scroll(2);
        window.Range.First.Should().Be(2);
        window.Scroll(-2);

        window.Range.First.Should().Be(0);
    }
}
