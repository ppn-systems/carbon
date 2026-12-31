// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Status.Villages;
using Carbon.Maps.Landmarks;
using Carbon.Testing;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The banner on entering a village (ADR-152 D5).</summary>
public sealed class VillageArrivalTests
{
    private const ulong Seed = 1337UL;

    private static readonly PointOfInterest s_village = new(PointOfInterestKind.RiverVillage, 100, 100, 36);

    [Fact]
    public void Entering_IsAnnouncedOnce_AndNotWhenOneWalksAlongTheEdge()
    {
        ManualClock clock = new();
        VillageArrival arrival = new(clock);

        Assert.False(Walk(arrival, 160));
        Assert.True(Walk(arrival, 135));
        Assert.False(Walk(arrival, 134));

        // In and out across the radius, within the margin: the village was never left.
        for (int step = 0; step < 20; step++)
        {
            clock.Advance(TimeSpan.FromMinutes(1));
            Assert.False(Walk(arrival, 148));
            Assert.False(Walk(arrival, 135));
        }
    }

    [Fact]
    public void Entering_TheSameVillageAgain_IsQuietForFiveMinutes()
    {
        ManualClock clock = new();
        VillageArrival arrival = new(clock);
        Assert.True(Walk(arrival, 120));

        Assert.False(Walk(arrival, 149));
        clock.Advance(TimeSpan.FromMinutes(4));
        Assert.False(Walk(arrival, 120));

        Assert.False(Walk(arrival, 149));
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.True(Walk(arrival, 120));
    }

    [Fact]
    public void Entering_AnotherWorld_IsAnotherArrival()
    {
        VillageArrival arrival = new(new ManualClock());
        Assert.True(arrival.TryArrive(Seed, 100, 100, s_village, out _));
        Assert.True(arrival.TryArrive(2UL, 100, 100, s_village, out PointOfInterest village));
        Assert.Equal(s_village, village);
    }

    [Fact]
    public void Banner_UnderReduceMotion_OnlyFades()
    {
        VillageBannerWidget moving = new();
        VillageBannerWidget still = new() { ReduceMotion = true };
        foreach (VillageBannerWidget banner in new[] { moving, still })
        {
            banner.Show(Seed, s_village);
            banner.Step(0.05f);
        }

        Assert.NotEqual(0f, moving.Motion.OffsetY);
        Assert.Equal(0f, still.Motion.OffsetY);
        Assert.InRange(still.Motion.Opacity, 0.01f, 0.99f);

        still.Step(VillageBannerWidget.ShowSeconds);
        Assert.False(still.IsVisible);
    }

    // The hero walks along the row of the village's centre; the village is under them within its radius.
    private static bool Walk(VillageArrival arrival, int tileX) =>
        arrival.TryArrive(Seed, tileX, 100, s_village.Contains(tileX, 100) ? s_village : null, out _);
}
