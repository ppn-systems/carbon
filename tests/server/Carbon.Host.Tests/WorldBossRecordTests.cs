// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.Host.Tests;

/// <summary>What the world boss does, recorded before it was parted (prompt 206).</summary>
public sealed class WorldBossRecordTests(ITestOutputHelper output)
{
    private const int FirstTurn = 1000;
    private const int Turns = 10;

    [Theory]
    [InlineData(5UL, 1337UL, "128,-165;50,82;296,-158;-177,357;287,-6;-57,276;-227,363;-189,357;299,-155;71,-114")]
    [InlineData(9UL, 4242UL, "-161,273;-67,349;176,203;-158,-156;152,-236;-81,58;75,-76;170,-178;-67,219;-187,-65")]
    public void Search_DrawsTheSameTilesForTenTurns(ulong secret, ulong seed, string recorded)
    {
        WorldBossFixture f = new(secret: secret, seed: seed);
        List<string> tiles = [];
        for (int turn = FirstTurn; turn < FirstTurn + Turns; turn++)
        {
            f.At(-600, turn);
            f.Settle();
            f.World.WorldBoss.WorldBossPhase.Should().Be(WorldBossPhase.Announced, $"turn {turn}");
            tiles.Add($"{(int)MathF.Floor(f.World.WorldBoss.WorldBossSpot.X / 32f)},{(int)MathF.Floor(f.World.WorldBoss.WorldBossSpot.Y / 32f)}");
        }

        output.WriteLine(string.Join(";", tiles));
        string.Join(";", tiles).Should().Be(recorded);
    }

    [Fact]
    public void OneSecond_TakesTheBoss_ThenTheClaims_ThenTheStatus()
    {
        WorldBossFixture f = new();
        f.Raise();
        f.World.LandBlowOnWorldBoss(1UL, f.BossMaxHealth - 1f);
        while (WorldProbe.Clock(f.World).CurrentTick % WorldBossFixture.TickRate != WorldBossFixture.TickRate - 1UL)
        {
            f.Step(1);
        }

        f.Sink.WorldBossStatuses.Clear();
        f.World.LandBlowOnWorldBoss(1UL, f.BossMaxHealth);
        f.World.Shared.BossClaims.Claims.Should().ContainSingle("the blow made the claim, before any second step");
        f.Step(1);

        // The claim was paid and the status built after it: the status shows what it paid.
        f.World.Shared.BossClaims.Claims.Should().BeEmpty();
        f.LastStatus().Phase.Should().Be(WorldBossPhase.Defeated);
        f.LastStatus().Gold.Should().BePositive();
    }
}
