// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Atmospherics.Particles;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Frame-stepped checks of the trample smoothing table: fixed 1/60 s steps, no sleeps, no wall clock.
/// </summary>
public sealed class FoliageTrampleCacheTests
{
    private const float Dt = 1f / 60f;

    [Fact]
    public void Smooth_BendIn_IsFasterThanRecovery()
    {
        FoliageTrampleCache cache = new();
        long key = FoliageTrampleCache.TileKey(3, 4);
        int frame = 0;

        // Bend in from rest for 6 frames (0.1 s).
        float bendIn = Step(cache, ref frame, key, 5f, 6);
        float bendInFraction = bendIn / 5f;

        // Settle at the bent state, then recover for the same 6 frames.
        Step(cache, ref frame, key, 5f, 300);
        float start = Step(cache, ref frame, key, 5f, 1);
        float afterSix = Step(cache, ref frame, key, 0f, 6);
        float recoveredFraction = 1f - (afterSix / start);

        bendInFraction.Should().BeGreaterThan(recoveredFraction * 2f, "a plant springs up faster than it settles back");
    }

    [Fact]
    public void Smooth_Recovery_ReturnsExactlyZero_AndReleasesSlot()
    {
        FoliageTrampleCache cache = new();
        long key = FoliageTrampleCache.TileKey(-7, 12);
        int frame = 0;

        Step(cache, ref frame, key, 5f, 60);
        cache.Count.Should().Be(1, "a bent plant holds a slot");

        float last = Step(cache, ref frame, key, 0f, 1200);

        last.Should().Be(0f, "the bend settles to exactly zero after recovery");
        cache.Count.Should().Be(0, "a plant at rest gives its slot back");
    }

    [Fact]
    public void Smooth_MoreThanCapacityDistinctKeys_StillWorks()
    {
        FoliageTrampleCache cache = new();
        int frame = 0;

        for (int k = 0; k < FoliageTrampleCache.Capacity * 3; k++)
        {
            long key = FoliageTrampleCache.TileKey(k, -k);
            Step(cache, ref frame, key, 1f, 1);
            Step(cache, ref frame, key, 0f, 300);
        }

        cache.Count.Should().Be(0, "every recovered plant released its slot");

        long fresh = FoliageTrampleCache.TileKey(99_999, 1);
        float afterThirty = Step(cache, ref frame, fresh, 1f, 30);
        afterThirty.Should().BeGreaterThan(0.9f, "a new plant still bends normally after the table has cycled");
    }

    [Fact]
    public void Smooth_HeldEntries_RemainCorrectWhileOthersRelease()
    {
        FoliageTrampleCache cache = new();
        const int keyCount = 300;
        long[] keys = new long[keyCount];
        for (int i = 0; i < keyCount; i++)
        {
            keys[i] = FoliageTrampleCache.TileKey(i * 7, i * 3);
        }

        int frame = 0;
        for (int step = 0; step < 600; step++)
        {
            frame++;
            cache.BeginFrame(frame * Dt);
            for (int i = 0; i < keyCount; i++)
            {
                cache.Smooth(keys[i], i % 2 == 0 ? 1f : 0f);
            }
        }

        cache.Count.Should().Be(keyCount / 2, "only the held (even) plants still occupy slots");

        frame++;
        cache.BeginFrame(frame * Dt);
        for (int i = 0; i < keyCount; i++)
        {
            float value = cache.Smooth(keys[i], i % 2 == 0 ? 1f : 0f);
            if (i % 2 == 0)
            {
                value.Should().BeGreaterThan(0.99f, "held plant {0} kept its bend through the reshuffles", i);
            }
            else
            {
                value.Should().Be(0f, "released plant {0} is at rest", i);
            }
        }
    }

    // Advances `frames` fixed steps toward `target` for one key and returns the last value.
    private static float Step(FoliageTrampleCache cache, ref int frame, long key, float target, int frames)
    {
        float value = 0f;
        for (int i = 0; i < Math.Max(frames, 1); i++)
        {
            frame++;
            cache.BeginFrame(frame * Dt);
            value = cache.Smooth(key, target);
        }

        return value;
    }
}
