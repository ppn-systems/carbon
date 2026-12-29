// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using Carbon.Maps.Landmarks.Balloons;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology.Rivers;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Landmarks.Outposts;
using Carbon.Testing;
using Carbon.Maps.Building.Structures;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>What a request of <see cref="SitePrewarmer"/> asks the resolvers for (ADR-114).</summary>
[Collection(GenerationAllocationGroup.Name)]
public sealed class SitePrewarmerRequestTests
{
    // More than either cache holds, so whatever was there before is pushed out.
    private const int Others = 4200;
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(60);

    private readonly PointOfInterestResolver _landmarks;
    private readonly CaveEntranceResolver _caves;
    private readonly WildBalloonResolver _balloons;
    private readonly OutpostResolver _outposts;
    private readonly SitePrewarmer _prewarmer;

    public SitePrewarmerRequestTests()
    {
        Ocean ocean = new();
        _landmarks = new PointOfInterestResolver(1UL, ocean, ocean, StructureCatalog.LoadEmbedded());
        _caves = new CaveEntranceResolver(1UL, ocean, ocean, _landmarks);
        _balloons = new WildBalloonResolver(1UL, ocean, ocean, _landmarks, _caves, new Lazy<(int X, int Y)>(() => (0, 0)));
        _outposts = new OutpostResolver(1UL, ocean, ocean, _landmarks, _caves, _balloons, new Lazy<(int X, int Y)>(() => (0, 0)));
        _prewarmer = new SitePrewarmer(_landmarks, _caves, _balloons, _outposts, []);
    }

    [Fact]
    public void Request_ForAWantedCellThatOthersPushedOut_AsksForItAgain()
    {
        this.RequestAndSettle();
        for (int i = 0; i < Others; i++)
        {
            _ = _landmarks.GetSite(10_000 + i, 0);
            _ = _caves.GetCell(10_000 + i, 0);
        }

        _landmarks.HasSite(0, 0).Should().BeFalse("the other sites pushed it out");
        _caves.HasCell(0, 0).Should().BeFalse("the other cells pushed it out");

        this.RequestAndSettle();

        _landmarks.HasSite(0, 0).Should().BeTrue();
        _caves.HasCell(0, 0).Should().BeTrue();
    }

    [Fact]
    public void Request_WithEveryWantedCellThere_AllocatesNothing()
    {
        this.RequestAndSettle();

        AllocationResult window = AllocationProbe.Measure(
            iterations: 1000, warmupIterations: 1000, _ => _prewarmer.Request(0, 0, chunkRadius: 2, stream: 1UL));

        window.Bytes.Should().Be(0);
    }

    private void RequestAndSettle()
    {
        _prewarmer.Request(0, 0, chunkRadius: 2, stream: 1UL);
        SpinWait.SpinUntil(() => _prewarmer.IsIdle, s_timeout).Should().BeTrue("the background work settles");
    }

    // No site and no entrance can stand in the sea, so a cell costs next to nothing to resolve.
    private sealed class Ocean : ITileSource, IRiverDistanceSource
    {
        public MapTile SampleTile(int worldX, int worldY) => new(BiomeKind.DeepOcean, 0f, 0f, 0f, IsSolid: true, Variant: 0);

        public float GetDistance(int worldX, int worldY) => float.MaxValue;

        public float GetCoastDistance(int worldX, int worldY) => 0f;

        public float GetDistance(int worldX, int worldY, out float waterDepth)
        {
            waterDepth = 0f;
            return float.MaxValue;
        }
    }
}
