// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client's list of what a prop yields, held against the server's harvest table.</summary>
public sealed class PropYieldsTests
{
    [Fact]
    public void EveryBreakableProp_IsPickedAsTheItemItsHarvestEntryNames()
    {
        PropHarvestTable harvest = PropHarvestTable.LoadEmbedded();
        SyncedItemCatalog items = new();
        // A motherlode yields the ore of its mine's band, so no one item names it (ADR-194 D8).
        MapPropKind[] breakable = [.. Enum.GetValues<MapPropKind>().Where(static kind =>
            kind != MapPropKind.Motherlode && MapProp.BaselineDestructibility(kind).IsDestructible)];

        PropYields.All.Keys.Order().Should().Equal(breakable.Order(), "every breakable prop has a harvest entry and nothing else does");
        foreach (MapPropKind kind in breakable)
        {
            harvest.TryGet(kind, out PropHarvestRule rule).Should().BeTrue();
            PropYields.All[kind].Should().Be(rule.ItemCode, $"that is what a {kind} drops");
            items.Rules.ItemCatalog.TryGetByCode(rule.ItemCode, out _).Should().BeTrue($"the catalog knows {rule.ItemCode}");
        }
    }
}
