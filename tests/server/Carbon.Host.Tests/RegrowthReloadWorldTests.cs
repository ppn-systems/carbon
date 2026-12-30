// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Application.World;
using Carbon.Application.World.Core;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Survival.Config;
using Carbon.Survival.Food;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-014, ADR-040: a reload changes the regrowth rules under a stump that is already waiting.</summary>
public sealed class RegrowthReloadWorldTests
{
    private const int TickRate = RegrowthWorldFixture.TickRate;

    [Fact]
    public async Task ApplyGameData_WhileAStumpWaits_KeepsItsTimeAndTimesTheNextStageByTheNewRules()
    {
        (int x, int y) = RegrowthWorldFixture.FindProp(static p => MapProp.IsTree(p.Type), outsideClearing: true);
        ItemSlot axe = new(StarterGameCatalog.WoodAxe, 1, 0, 120f);
        using RegrowthWorldFixture f = await RegrowthWorldFixture.CreateAsync(RegrowthWorldFixture.Rules(), x, y, axe).ConfigureAwait(true);
        _ = f.StrikeUntil(x, y, static p => p.Stage == TreeGrowthStage.Stump);

        Apply(f.World, PropRegrowthRules.LoadFromJson(
            """
            {
              "unseenWithinTiles": 8,
              "blockedRetrySeconds": 2,
              "regrowSeconds": { "bush": 600 },
              "trees": {
                "deferWithinTiles": 0,
                "stump": { "seconds": 60, "durability": 30, "yield": 1, "saplingChance": 0.5 },
                "sapling": { "seconds": 12, "durability": 10, "yield": 0 },
                "young": { "seconds": 20, "durabilityShare": 0.5, "yield": 2 },
                "mature": { "yield": 3, "saplingChance": 0.2 },
                "dig": { "bareHandDamage": 4, "axeEfficiency": 0.5 }
              }
            }
            """));

        f.Step(7 * TickRate);
        f.Probe(x, y).Should().Be((false, TreeGrowthStage.Sapling), "the stump keeps the six seconds it was given when the tree fell");
        f.Step(6 * TickRate);
        f.Probe(x, y).Stage.Should().Be(TreeGrowthStage.Sapling, "the sapling waits the twelve seconds of the new rules, not the four of the old");
        f.Step(7 * TickRate);
        f.Probe(x, y).Stage.Should().Be(TreeGrowthStage.Young);
    }

    private static void Apply(AuthoritativeWorld world, PropRegrowthRules rules)
    {
        string configDir = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        NeedsConfig needs = NeedsConfig.LoadFromJson(File.ReadAllText(Path.Combine(configDir, "needs.json")));
        FoodCatalog food = FoodCatalog.LoadFromJson(File.ReadAllText(Path.Combine(configDir, "food.json")), needs.FoodMax);
        world.ApplyGameData(new WorldCatalogSnapshot(GameEconomy.LoadFromDirectory(configDir), needs, food, PropRegrowth: rules));
    }
}
