// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Hud.Festivals;
using Carbon.Economy.Seasons;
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
        // Twice: the first cache hit creates the key comparer once.
        DrawOnce(labels, items, festival);
        DrawOnce(labels, items, festival);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            DrawOnce(labels, items, festival);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static void DrawOnce(FestivalShopLabels labels, SyncedItemCatalog items, Festival festival)
    {
        _ = labels.Tokens(items, festival, SeasonKind.Christmas, 12, 1);
        _ = labels.Ends(1_798_909_200L, 1);
        for (int row = 0; row < festival.Offers.Length && row < FestivalWindowLayout.MaxRows; row++)
        {
            _ = labels.Name(items, row, festival.Offers[row].ItemId, 1);
            _ = labels.Price(row, festival.Offers[row].Tokens, 1);
        }
    }
}
