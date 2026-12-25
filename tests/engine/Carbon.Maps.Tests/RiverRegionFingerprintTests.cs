// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Runtime.InteropServices;
using Carbon.Maps.Generators.Stages;
using Carbon.Maps.Hydrology.Rivers;
using Carbon.Primitives.Hashing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// Golden fingerprints of every byte of whole river regions, so the tiles a lattice skips are held too: the pools where a
/// river ends inland, the lakes that reach over a region's edge and the fords.
/// </summary>
public sealed class RiverRegionFingerprintTests
{
    private const float Frequency = 0.0008f;

    [Theory]
    [InlineData(4242UL, 7244263489755169113UL)]
    [InlineData(1UL, 12408530747776205652UL)]
    [InlineData(987654321UL, 12659324495529066061UL)]
    public void Build_WholeRegions_MatchTheGoldenFingerprint(ulong seed, ulong golden)
    {
        RiverRegionBuilder builder = new(seed, new RoutingReliefBlocks(new ElevationStage(seed, Frequency)));

        ulong hash = Fnv1a64.OffsetBasis;
        for (int ry = -2; ry <= 1; ry++)
        {
            for (int rx = -2; rx <= 1; rx++)
            {
                hash = Append(hash, builder.Build(rx, ry, static () => { }));
            }
        }

        hash.Should().Be(golden);
    }

    // Regions picked for their pools: one pool that reaches into two regions (twice), and two pools in one region.
    [Fact]
    public void Build_RegionsWithPoolsAcrossAnEdge_MatchTheGoldenFingerprint()
    {
        ulong hash = Fnv1a64.OffsetBasis;
        foreach ((ulong seed, int rx, int ry) in new[]
        {
            (987654321UL, -2, -5), (987654321UL, -1, -5), (987654321UL, 5, -4), (7UL, -1, 1), (7UL, 0, 1),
        })
        {
            RiverRegionBuilder builder = new(seed, new RoutingReliefBlocks(new ElevationStage(seed, Frequency)));
            hash = Append(hash, builder.Build(rx, ry, static () => { }));
        }

        hash.Should().Be(5081141890574712907UL);
    }

    private static ulong Append(ulong hash, RiverRegion region)
    {
        hash = Fnv1a64.Append(hash, region.DistanceField);
        hash = Fnv1a64.Append(hash, region.DepthField);
        return Fnv1a64.Append(hash, MemoryMarshal.AsBytes<float>(region.CoastDistance));
    }
}
