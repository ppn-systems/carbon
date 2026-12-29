// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Contracts.Entities.Growth;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Simulation.ECS.Components;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-021: what a recompute leaves of the vitals and of the tool in hand.</summary>
public sealed class DerivedStatsTests
{
    private static readonly ItemRules s_rules = ItemRules.LoadShippedDefaults();

    [Fact]
    public void Recompute_DeadPlayerLevelsUp_StaysAtZeroHealth()
    {
        // A dead player's arrow still in flight can kill a monster and level them up (ADR-031): that must not revive them.
        ProgressionFixture f = new(potential: 500UL);
        f.Player.IsDead = true;
        f.Simulation.Entities.SetHealth(f.Player.Entity, new HealthComponent(0f, f.Player.Stats.MaxHealth));
        (float Health, float Mana, float Stamina) previous = VitalPools.Capture(f.Player);
        f.Player.Progression.AddAttribute(PrimaryAttributeId.MaxHealth, 1);

        f.Derived.Recompute(f.Player);
        VitalPools.AddGrowth(f.Simulation, f.Player, previous);

        f.Simulation.Entities.GetHealth(f.Player.Entity).Current.Should().Be(0f, "only a respawn request brings a dead player back");
    }

    [Fact]
    public void Recompute_ToolAndEmptyHotbarSlots_FindsTheHarvestTierOfTheHeldOne()
    {
        ProgressionFixture f = new();
        ItemArchetype? bestTool = null;
        foreach (ItemArchetype item in s_rules.Items.All)
        {
            if (item.Category == ItemCategory.Tool && (bestTool is null || item.HarvestTier > bestTool.HarvestTier))
            {
                bestTool = item;
            }
        }

        f.Player.Inventory.SetSlot(1, new ItemSlot(bestTool!.Id, 1));

        f.Derived.Recompute(f.Player, 1);
        f.Player.Session.SelectedHarvestTier.Should().Be(bestTool.HarvestTier);
        f.Player.Session.SelectedHotbarSlot.Should().Be(1);

        f.Derived.Recompute(f.Player, 0);
        f.Player.Session.SelectedHarvestTier.Should().Be(0);
    }
}
