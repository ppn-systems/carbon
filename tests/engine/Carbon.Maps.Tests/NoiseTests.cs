// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Noise;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class NoiseTests
{
    [Fact]
    public void SimplexNoise2D_EvaluatesWithinBounds()
    {
        SimplexNoise2D noise = new(42UL);

        for (float y = 0f; y < 10f; y += 1.5f)
        {
            for (float x = 0f; x < 10f; x += 1.5f)
            {
                float val = noise.Evaluate(x, y);
                Assert.InRange(val, -1.0f, 1.0f);
            }
        }
    }

    /// <summary>
    /// The land of a seed is made of these values, on the server and on every client, so not one bit of them may change:
    /// a sum in another order or a fused multiply-add already moves a coast.
    /// </summary>
    [Fact]
    public void Evaluate_ManyPoints_GivesEveryBitOfTheRecordedValues()
    {
        SimplexNoise2D noise = new(1337UL);
        ulong fingerprint = 14695981039346656037UL;
        for (int i = 0; i < 20_000; i++)
        {
            // Near the origin and far out, across cells on both sides of zero, on the diagonal and on whole numbers.
            float scale = (i & 3) switch { 0 => 0.01f, 1 => 1f, 2 => 97f, _ => 0.25f };
            float x = ((i * 37 % 401) - 200) * scale;
            float y = i % 11 == 0 ? x : ((i * 91 % 397) - 198) * scale;
            fingerprint = (fingerprint ^ BitConverter.SingleToUInt32Bits(noise.Evaluate(x, y) + 0f)) * 1099511628211UL;
        }

        Assert.Equal(4875357032900120889UL, fingerprint);
    }

    [Fact]
    public void FractalNoise2D_EvaluatesWithinNormalizedRange()
    {
        FractalNoise2D noise = new(1337UL);

        for (float y = -5f; y < 5f; y += 1.0f)
        {
            for (float x = -5f; x < 5f; x += 1.0f)
            {
                float val = noise.Evaluate(x, y, octaves: 4);
                Assert.InRange(val, 0.0f, 1.0f);
            }
        }
    }

    [Fact]
    public void DomainWarp2D_SameSeed_ProducesExactMatch()
    {
        DomainWarp2D w1 = new(100UL);
        DomainWarp2D w2 = new(100UL);

        for (int i = 0; i < 20; i++)
        {
            float v1 = w1.EvaluateWithCoarse(i * 0.1f, i * 0.2f, 0.2f, 4, 2, out float c1);
            float v2 = w2.EvaluateWithCoarse(i * 0.1f, i * 0.2f, 0.2f, 4, 2, out float c2);
            Assert.Equal(c1, c2);
            Assert.Equal(v1, v2);
        }
    }
}
