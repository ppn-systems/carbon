// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Audio.Voices;
using FluentAssertions;
using Xunit;

namespace Carbon.Graphics.Audio.Tests;

public sealed class VoicePoolTests
{
    [Fact]
    public void Acquire_FillsUpToCapacity_ThenNeverExceedsIt()
    {
        VoicePool pool = new(4);
        for (int i = 0; i < 10; i++)
        {
            pool.Acquire(cueIndex: i, priority: 50, maxInstances: 8, out _).Should().BeGreaterThanOrEqualTo(0);
        }

        pool.ActiveCount.Should().Be(4);
    }

    [Fact]
    public void Acquire_PoolFull_EvictsLowestPriorityVoice()
    {
        VoicePool pool = new(3);
        int low = pool.Acquire(0, priority: 10, 8, out _);
        _ = pool.Acquire(1, priority: 50, 8, out _);
        _ = pool.Acquire(2, priority: 50, 8, out _);

        int slot = pool.Acquire(3, priority: 60, 8, out bool evicted);

        evicted.Should().BeTrue();
        slot.Should().Be(low);
        pool.CueAt(slot).Should().Be(3);
    }

    [Fact]
    public void Acquire_PoolFullOfHigherPriority_RefusesQuieterCue()
    {
        VoicePool pool = new(2);
        _ = pool.Acquire(0, priority: 90, 8, out _);
        _ = pool.Acquire(1, priority: 90, 8, out _);

        pool.Acquire(2, priority: 20, 8, out bool evicted).Should().Be(-1);
        evicted.Should().BeFalse();
        pool.CountOf(2).Should().Be(0);
    }

    [Fact]
    public void Acquire_EqualPriority_EvictsOldest()
    {
        VoicePool pool = new(2);
        int oldest = pool.Acquire(0, 50, 8, out _);
        _ = pool.Acquire(1, 50, 8, out _);

        pool.Acquire(2, 50, 8, out _).Should().Be(oldest);
    }

    [Fact]
    public void Acquire_CueAtInstanceCap_ReusesItsOwnOldestVoice()
    {
        VoicePool pool = new(8);
        int first = pool.Acquire(5, 50, maxInstances: 2, out _);
        _ = pool.Acquire(5, 50, maxInstances: 2, out _);

        int third = pool.Acquire(5, 50, maxInstances: 2, out bool evicted);

        evicted.Should().BeTrue();
        third.Should().Be(first);
        pool.CountOf(5).Should().Be(2);
    }

    [Fact]
    public void Release_BumpsNothingButFreesSlot_AndReacquireChangesGeneration()
    {
        VoicePool pool = new(1);
        int slot = pool.Acquire(0, 50, 1, out _);
        int generation = pool.GenerationAt(slot);
        pool.Release(slot);
        pool.IsActive(slot).Should().BeFalse();

        _ = pool.Acquire(0, 50, 1, out _);
        pool.GenerationAt(slot).Should().NotBe(generation);
    }

    [Fact]
    public void TryStart_InsideCooldown_IsRefused_AfterItIsAllowed()
    {
        CueCooldowns cooldowns = new(2);
        cooldowns.TryStart(0, 0.1f, now: 1.0).Should().BeTrue();
        cooldowns.TryStart(0, 0.1f, now: 1.05).Should().BeFalse();
        cooldowns.TryStart(1, 0.1f, now: 1.05).Should().BeTrue("cooldowns are per cue");
        cooldowns.TryStart(0, 0.1f, now: 1.11).Should().BeTrue();
        cooldowns.TryStart(0, 0f, now: 1.11).Should().BeTrue("no cooldown means always");
        cooldowns.TryStart(9, 0f, now: 2).Should().BeFalse("unknown cue");
    }
}
