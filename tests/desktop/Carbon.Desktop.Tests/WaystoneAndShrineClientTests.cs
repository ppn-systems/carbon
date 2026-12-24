// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Contracts.Common;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.World.Travel;
using Carbon.Desktop.Hud.Travel;
using Carbon.Desktop.Networking.Session;
using Carbon.Maps.Biomes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the client shows for waystones and shrines (ADR-126).</summary>
public sealed class WaystoneAndShrineClientTests
{
    [Fact]
    public void Sort_PutsTheCurrentWorldFirst_ThenTheNearest()
    {
        WaystoneDestinationView[] entries =
        [
            Entry(1UL, "skyhaven", 0, 0),
            Entry(2UL, "overworld", 50, 0),
            Entry(3UL, "caverns", 0, 0),
            Entry(4UL, "overworld", 5, 0),
        ];

        WaystoneRows.Sort(entries, "overworld", 0, 0);

        entries.Select(e => e.Id).Should().Equal(4UL, 2UL, 3UL, 1UL);
    }

    [Theory]
    [InlineData(0, -10, 0)]
    [InlineData(10, -10, 1)]
    [InlineData(10, 0, 2)]
    [InlineData(10, 10, 3)]
    [InlineData(0, 10, 4)]
    [InlineData(-10, 10, 5)]
    [InlineData(-10, 0, 6)]
    [InlineData(-10, -10, 7)]
    [InlineData(0, 0, -1)]
    public void Bearing_CountsClockwiseFromNorth(int tileX, int tileY, int expected) =>
        WaystoneRows.Bearing(0, 0, tileX, tileY).Should().Be(expected);

    [Fact]
    public void DistanceTiles_IsTheStraightLine() => WaystoneRows.DistanceTiles(1, 1, 4, 5).Should().Be(5);

    [Fact]
    public void WindowModel_PagesTheList_AndKnowsTheStoneUsed()
    {
        WaystoneDestinationView[] entries = [.. Enumerable.Range(0, 11).Select(i => Entry((ulong)i, "overworld", i, 7))];
        WaystoneView view = new(1U, OpStatus.Ok, 3, 7, entries);

        WaystoneWindowModel.IsFor(view, (3, 7)).Should().BeTrue();
        WaystoneWindowModel.IsFor(view, (4, 7)).Should().BeFalse();
        WaystoneWindowModel.PageCount(11).Should().Be(2);
        WaystoneWindowModel.Here(view, "overworld").Should().Be(3);
        WaystoneWindowModel.Here(view, "caverns").Should().Be(-1);
        WaystoneWindowModel.EntryAt(view, 1, 2).Should().Be(10);
        WaystoneWindowModel.EntryAt(view, 1, 3).Should().Be(-1);
    }

    [Fact]
    public void ShrineView_IsSpentOnlyOnItsDayAndTile()
    {
        int today = ShrineView.DayOf(new DateTimeOffset(2026, 3, 1, 23, 59, 59, TimeSpan.Zero));
        ShrineView view = new(today, [4], [9]);

        view.IsSpent(4, 9, today).Should().BeTrue();
        view.IsSpent(9, 4, today).Should().BeFalse();
        view.IsSpent(4, 9, ShrineView.DayOf(new DateTimeOffset(2026, 3, 2, 0, 0, 0, TimeSpan.Zero))).Should().BeFalse();
    }

    [Theory]
    [InlineData(OpStatus.Conflict, "refusal.shrine.used")]
    [InlineData(OpStatus.RateLimited, "refusal.shrine.limit")]
    public void RefusedPrayer_SaysWhy(OpStatus status, string key) =>
        RefusalNotices.KeyFor(MapOpCode.ShrinePray, status).Should().Be(key);

    private static WaystoneDestinationView Entry(ulong id, string world, int tileX, int tileY) =>
        new(id, string.Empty, WaystoneDestinationKind.Waystone, world, tileX, tileY, BiomeKind.LushPlains);
}
