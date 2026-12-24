// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using Carbon.Maps.Generators.Stages;
using Carbon.Maps.Hydrology.Rivers;
using Carbon.Primitives.Hashing;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>
/// Golden fingerprints of the water the river network answers with: distance, depth and coast distance on a lattice, whatever
/// the order the tiles are asked in and whether the regions were built in the background.
/// </summary>
[Collection(GenerationAllocationGroup.Name)]
public sealed class RiverNetworkFingerprintTests
{
    private const float Frequency = 0.0008f;

    // The lattice crosses the origin, so it covers negative and positive regions and their seams.
    private const int Origin = -768;
    private const int Step = 7;
    private const int PointsPerSide = 220;

    public enum Order
    {
        InOrder,
        Reversed,
        AfterPrewarm,
    }

    [Theory]
    [InlineData(4242UL, 16289721437000808856UL, Order.InOrder)]
    [InlineData(4242UL, 16289721437000808856UL, Order.Reversed)]
    [InlineData(4242UL, 16289721437000808856UL, Order.AfterPrewarm)]
    [InlineData(1UL, 5345846685321219556UL, Order.InOrder)]
    [InlineData(1UL, 5345846685321219556UL, Order.Reversed)]
    [InlineData(1UL, 5345846685321219556UL, Order.AfterPrewarm)]
    [InlineData(987654321UL, 14528965068156495340UL, Order.InOrder)]
    [InlineData(987654321UL, 14528965068156495340UL, Order.Reversed)]
    [InlineData(987654321UL, 14528965068156495340UL, Order.AfterPrewarm)]
    public void Network_Lattice_MatchesTheGoldenFingerprint(ulong seed, ulong golden, Order order)
    {
        RiverNetwork network = new(seed, new ElevationStage(seed, Frequency));
        if (order == Order.AfterPrewarm)
        {
            const int Radius = (Step * PointsPerSide / 2) + 1;
            network.Prewarm(Origin + Radius, Origin + Radius, Radius, stream: 1UL);
            System.Threading.SpinWait.SpinUntil(() => network.Regions.PendingBuilds == 0, TimeSpan.FromSeconds(60)).Should().BeTrue();
        }

        float[] values = new float[PointsPerSide * PointsPerSide * 3];
        int wet = 0;
        int nearCoast = 0;
        for (int n = 0; n < PointsPerSide * PointsPerSide; n++)
        {
            int i = order == Order.Reversed ? (PointsPerSide * PointsPerSide) - 1 - n : n;
            int x = Origin + (i % PointsPerSide * Step);
            int y = Origin + (i / PointsPerSide * Step);
            values[i * 3] = network.GetDistance(x, y, out float depth);
            values[(i * 3) + 1] = depth;
            values[(i * 3) + 2] = network.GetCoastDistance(x, y);
            wet += depth > 0f ? 1 : 0;
            nearCoast += values[(i * 3) + 2] > 0f ? 1 : 0;
        }

        wet.Should().BeGreaterThan(0, "the lattice must cover water, or the fingerprint proves little");
        ulong hash = Fnv1a64.OffsetBasis;
        Span<byte> bytes = stackalloc byte[4];
        foreach (float value in values)
        {
            BinaryPrimitives.WriteInt32LittleEndian(bytes, BitConverter.SingleToInt32Bits(value));
            hash = Fnv1a64.Append(hash, bytes);
        }

        hash.Should().Be(golden, "{0} cells of the lattice are sea", nearCoast);
    }
}
