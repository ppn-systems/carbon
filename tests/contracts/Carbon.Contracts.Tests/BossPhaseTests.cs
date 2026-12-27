// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using FluentAssertions;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>The boss visual phase derived from replicated health.</summary>
public sealed class BossPhaseTests
{
    [Theory]
    [InlineData(100f, 1)]
    [InlineData(71f, 1)]
    [InlineData(70f, 2)]
    [InlineData(46f, 2)]
    [InlineData(45f, 3)]
    [InlineData(1f, 3)]
    [InlineData(0f, 0)]
    public void Resolve_Boss_FollowsHealthFraction(float current, int expected) =>
        BossPhase.Resolve(MonsterRank.Boss, current, 100f).Should().Be(expected);

    [Fact]
    public void Resolve_NonBossOrUnknownHealth_IsZero()
    {
        BossPhase.Resolve(MonsterRank.Elite, 50f, 100f).Should().Be(0);
        BossPhase.Resolve(MonsterRank.Boss, 50f, 0f).Should().Be(0);
    }
}
