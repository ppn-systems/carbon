// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Combat.Attacks;
using Carbon.Combat.Components;
using FluentAssertions;
using Xunit;

namespace Carbon.Combat.Tests;

public sealed class FairFightTests
{
    private static AttackProfile Limited(float minHp, float maxHp) =>
        new() { MaxRange = 32f, AreaRadius = 16f, HalfAngleRadians = 1f, ActiveTicks = 1, MinHpFraction = minHp, MaxHpFraction = maxHp };

    [Fact]
    public void Validate_OnlyALowerHealthLimit_IsAcceptedAsCanUseAtReadsIt()
    {
        AttackProfile profile = Limited(0.5f, 0f);

        Action validate = profile.Validate;

        validate.Should().NotThrow();
        profile.CanUseAt(0, 0.9f).Should().BeTrue();
        profile.CanUseAt(0, 0.4f).Should().BeFalse();
    }

    [Theory]
    [InlineData(0.8f, 0.5f)]
    [InlineData(1.5f, 0f)]
    [InlineData(0f, -0.5f)]
    [InlineData(-0.1f, 0f)]
    public void Validate_AWindowNoHealthFits_IsRefused(float minHp, float maxHp)
    {
        Action validate = () => Limited(minHp, maxHp).Validate();

        validate.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void RecentHurters_KeepTheLatestFirstAndEachOnce_AndForgetTheOldest()
    {
        Guid[] players = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
        RecentHurtersComponent hurters = default;

        hurters = Noted(hurters, players[0], players[1], players[0]);

        (hurters[0], hurters[1], hurters[2]).Should().Be((players[0], players[1], Guid.Empty));

        hurters = Noted(hurters, players[2], players[3], players[4]);

        (hurters[0], hurters[1], hurters[2], hurters[3]).Should().Be((players[4], players[3], players[2], players[0]));
    }

    private static RecentHurtersComponent Noted(RecentHurtersComponent hurters, params Guid[] players)
    {
        foreach (Guid player in players)
        {
            hurters = RecentHurtersRule.Note(hurters, player);
        }

        return hurters;
    }
}
