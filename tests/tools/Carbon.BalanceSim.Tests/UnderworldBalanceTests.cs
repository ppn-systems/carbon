// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Carbon.Maps.Generators;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.BalanceSim.Tests;

/// <summary>An hour in the underworld against an hour on the surface (ADR-227), which leaves the surface's pace alone.</summary>
public sealed class UnderworldBalanceTests
{
    [Theory]
    [InlineData(1.19d, true)]
    [InlineData(1.2d, false)]
    [InlineData(1.4d, false)]
    [InlineData(1.41d, true)]
    public void Check_AnHourOutsideTheBand_IsCritical(double worth, bool flagged)
    {
        HuntingHour above = new(80d, 100d, 100d);
        HuntingHour below = new(80d, 100d * worth, 100d * worth);
        List<Violation> violations = [];

        UnderworldModel.Check([new UnderworldRow(50, above, below)], violations);

        violations.Any(v => v.Severity == Severity.Critical && v.Kind == "underworld-worth").Should().Be(flagged);
    }

    [Fact]
    public void Chests_OfTheRuins_AreCountedIntoTheHourBelow()
    {
        BalanceContent shipped = BalanceContent.LoadFromDirectory(RepositoryPaths.ConfigDirectory);
        UnderworldWorldGenerator ground = new(new ProceduralWorldGenerator(1337UL));

        (double chests, double gold) = UnderworldModel.Chests(shipped, new BalanceProfile(), ground, 20);
        (double none, double nothing) = UnderworldModel.Chests(shipped, new BalanceProfile { RuinReachTiles = 0d }, ground, 20);

        chests.Should().BeGreaterThan(0d, "ruins with chests lie under the land of level 20");
        gold.Should().BeGreaterThan(0d);
        (none, nothing).Should().Be((0d, 0d), "a hero who leaves them be earns nothing from them");
    }

    [Fact]
    public void GoldPerHour_OfTheSurface_DoesNotReadTheUnderworldsLoot()
    {
        BalanceContent shipped = BalanceContent.LoadFromDirectory(RepositoryPaths.ConfigDirectory);
        int changed = 0;
        BalanceContent richer = EditedConfig.Load("loot.json", document =>
        {
            foreach (JsonNode? table in document["tables"]!.AsArray())
            {
                if (table!["underworld"]?.GetValue<bool>() == true)
                {
                    table["goldBase"] = 300;
                    changed++;
                }
            }
        });

        changed.Should().BeGreaterThan(0);
        richer.Economy.HunterIncome.GoldPerHour(20, 100).Should().Be(shipped.Economy.HunterIncome.GoldPerHour(20, 100));
    }
}
