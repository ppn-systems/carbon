// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.IO;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Survival.Stamina;
using FluentAssertions;
using Xunit;

namespace Carbon.Survival.Tests;

/// <summary>A stronger weapon or tool of one kind never costs less stamina to swing than a weaker one (ADR-033).</summary>
public sealed class SwingCostLadderTests
{
    [Fact]
    public void ShippedSwingCosts_NeverFallAsTheTierRises_DefaultsIncluded()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        StaminaConfig config = StaminaConfig.LoadFromJson(File.ReadAllText(SurvivalTestWorld.FindConfigFile("stamina.json")));
        Dictionary<string, List<(int Tier, float Cost, string Code)>> ladders = [];
        foreach (ItemCatalogEntry entry in rules.ItemCatalog.All)
        {
            if (!rules.Items.TryGet(entry.Id, out ItemArchetype? item) || KindOf(item) is not { } kind)
            {
                continue;
            }

            if (!ladders.TryGetValue(kind, out List<(int, float, string)>? ladder))
            {
                ladders[kind] = ladder = [];
            }

            ladder.Add((rules.GetItemTier(entry.Id), config.GetSwingCost(item), entry.Code));
        }

        ladders.Keys.Should().BeEquivalentTo("melee", "axe", "pickaxe", "bow");
        List<string> cheaper = [];
        foreach (List<(int Tier, float Cost, string Code)> ladder in ladders.Values)
        {
            foreach ((int tier, float cost, string code) in ladder)
            {
                foreach ((int lowerTier, float lowerCost, string lowerCode) in ladder)
                {
                    if (tier > lowerTier && cost < lowerCost)
                    {
                        cheaper.Add($"{code} (tier {tier}, {cost}) < {lowerCode} (tier {lowerTier}, {lowerCost})");
                    }
                }
            }
        }

        cheaper.Should().BeEmpty();
    }

    // Staffs pay mana; hammers and rods have no ladder.
    private static string? KindOf(ItemArchetype item)
    {
        StaminaSwingKind swing = StaminaConfig.ClassifySwing(item);
        if (swing == StaminaSwingKind.Melee)
        {
            return "melee";
        }

        if (swing == StaminaSwingKind.Ranged)
        {
            return "bow";
        }

        if ((item.Capabilities & ToolCapabilities.ChopFlora) != 0)
        {
            return "axe";
        }

        return (item.Capabilities & ToolCapabilities.MineMineral) != 0 ? "pickaxe" : null;
    }
}
