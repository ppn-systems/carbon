// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Catalog;
using Carbon.Items.Harvesting;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Items.Tests;

/// <summary>What one of a crew gets for a stage of a motherlode (ADR-194 D8).</summary>
public sealed class MotherlodeShareTests
{
    [Fact]
    public void AShare_HoldsTheOreAndExperienceOfAsManyVeins()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        PropHarvestTable harvest = PropHarvestTable.LoadEmbedded();
        Harvester harvester = new(7UL, 0f, 0f, 1f);
        Span<HarvestDrop> drops = stackalloc HarvestDrop[MotherlodeShare.MaxDrops];

        HarvestYield share = MotherlodeShare.Resolve(
            rules, harvest, new LodeBreak(MapPropKind.GoldVein, 3, 9UL), in harvester, TestGameplayKeys.Entropy(1UL).KeyAt(5UL), 5UL, drops);

        harvest.TryGet(MapPropKind.GoldVein, out PropHarvestRule vein).Should().BeTrue();
        drops[0].Item.ItemId.Should().Be(rules.ItemCatalog.ResolveId(vein.ItemCode));
        drops[0].Item.Quantity.Should().Be(3 * vein.Quantity);
        share.Experience.Should().Be(3U * vein.Xp);
    }
}
