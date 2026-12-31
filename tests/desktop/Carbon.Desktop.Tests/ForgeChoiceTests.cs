// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Hud.Crafting.Forge;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The forge acts only on an item the player picked and that is still in its slot.</summary>
public sealed class ForgeChoiceTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const int Worn = PlayerInventoryLayout.BagLimit;

    private readonly SubstituteWorldSession _world = new();
    private readonly ForgeAnvilModalWidget _forge;

    public ForgeChoiceTests()
    {
        _forge = new ForgeAnvilModalWidget(_world, _world, new ItemCardFactory(_world, _world));
        _world.Inner.Items.Returns(new SyncedItemCatalog());
        _world.Inventory[0] = new ItemSlot(StarterGameCatalog.IronSword, 1);
        _world.Inventory[1] = new ItemSlot(StarterGameCatalog.IronSword, 1, UpgradeLevel: 7);
        _world.Inventory[Worn] = new ItemSlot(StarterGameCatalog.IronSword, 1, UpgradeLevel: 2);
    }

    public void Dispose() => ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();

    [Fact]
    public void ResolveTargetSlot_OnAFreshOpening_SuggestsAnItem() =>
        _forge.ResolveTargetSlot().Should().Be(Worn);

    [Fact]
    public void ResolveTargetSlot_AfterTheChosenItemLeft_ChoosesNothingUntilAPick()
    {
        this.Pick(1);
        _world.Inventory[1] = ItemSlot.Empty;

        _forge.ResolveTargetSlot().Should().Be(-1);
        _forge.EnchantMode = true;
        _forge.ResolveTargetSlot().Should().Be(-1, "another tab is not a new opening");
        _forge.EnchantMode = false;
        this.Pick(0);
        _forge.ResolveTargetSlot().Should().Be(0);
    }

    [Fact]
    public void ResolveTargetSlot_WhenAnotherItemTakesTheSlot_ChoosesNothing()
    {
        this.Pick(1);
        (_world.Inventory[1], _world.Inventory[5]) = (new ItemSlot(StarterGameCatalog.IronSword, 1), _world.Inventory[1]);

        _forge.ResolveTargetSlot().Should().Be(-1);
    }

    [Fact]
    public void ResolveTargetSlot_WhenTheChosenItemIsForged_KeepsIt()
    {
        this.Pick(1);
        _world.Inventory[1] = _world.Inventory[1] with { UpgradeLevel = 8 };

        _forge.ResolveTargetSlot().Should().Be(1);
    }

    [Fact]
    public void ResolveTargetSlot_AfterTheWindowClosed_SuggestsAgain()
    {
        this.Pick(1);
        _world.Inventory[1] = ItemSlot.Empty;
        _ = _forge.ResolveTargetSlot();

        _forge.Forget();

        _forge.ResolveTargetSlot().Should().Be(Worn);
    }

    // Clicks the gear row of the slot, as the player does.
    private void Pick(int slot)
    {
        _ = _forge.ResolveTargetSlot();
        (float ox, float oy) = ForgeAnvilLayout.ComputeOrigin(Width, Height);
        for (int row = 0; row < (ForgeAnvilLayout.GearRows * ForgeAnvilLayout.GearColumns); row++)
        {
            RectangleF rect = ForgeAnvilLayout.GetGearCellRect(ox, oy, row);
            _ = _forge.Click(new Vector2(rect.X + 5f, rect.Y + 5f), Width, Height);
            if (_forge.ResolveTargetSlot() == slot)
            {
                return;
            }
        }

        _forge.ResolveTargetSlot().Should().Be(slot, "its row is in the list");
    }
}
