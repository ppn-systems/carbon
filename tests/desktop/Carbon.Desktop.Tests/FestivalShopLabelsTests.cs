// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Seasons;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Hud.Activities.Festivals;
using Carbon.Economy.Seasons;
using Carbon.Testing;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class FestivalShopLabelsTests
{
    [Fact]
    public void Labels_OfAnUnchangedShop_AllocateNothing()
    {
        SyncedItemCatalog items = new();
        Festival festival = FestivalCatalog.Embedded.Get(SeasonKind.Christmas)!;
        FestivalShopLabels labels = new();
        AllocationResult window = AllocationProbe.Measure(100, warmupIterations: 100, _ => DrawOnce(labels, items, festival));

        Assert.True(window.Bytes == 0L, window.ToString());
    }

    private static void DrawOnce(FestivalShopLabels labels, SyncedItemCatalog items, Festival festival)
    {
        _ = labels.Tokens(items, festival, SeasonKind.Christmas, 12, 1);
        _ = labels.Ends(1_798_909_200L, 1);
        for (int row = 0; row < festival.Offers.Length && row < FestivalWindowLayout.MaxRows; row++)
        {
            _ = labels.Name(items, row, festival.Offers[row].ItemId, 1);
            _ = labels.Price(items, festival, row, festival.Offers[row].Tokens, 1);
        }
    }
}
