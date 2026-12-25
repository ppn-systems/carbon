// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Items.Harvesting;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A sapling cut before it has grown gives the sapling back and nothing else (ADR-040 D1).</summary>
public sealed class CutSaplingTests
{
    [Theory]
    [InlineData(MapPropKind.OakTree, false)]
    [InlineData(MapPropKind.PineTree, false)]
    [InlineData(MapPropKind.PalmTree, true)]
    public void CutSapling_BySwingOrKey_GivesTheSaplingNoExperienceAndNoHarvestCounted(MapPropKind tree, bool byKey)
    {
        GatheringRun run = new();
        (int x, int y) = run.NextSpot();
        run.Lay(tree, x, y, TreeGrowthStage.Sapling);
        run.Approach(x, y);
        run.Hold("iron_axe");
        ulong power = run.Hero.Power;

        if (byKey)
        {
            run.Harvest(x, y);
        }
        else
        {
            run.Swing(x, y);
        }

        run.IsGone(x, y).Should().BeTrue();
        run.World.GroundLoot.Entries.Select(e => e.Item.ItemId).Should().Equal(GatheringRun.Id(PropYield.SaplingCode));
        run.Hero.Power.Should().Be(power);
        run.Harvested.Should().Be(0U);
    }
}
