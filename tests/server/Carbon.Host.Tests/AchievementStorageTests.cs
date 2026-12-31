// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Progression.Achievements;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-108: progress through a store that fails or is slow, and the order of what is sent.</summary>
public sealed class AchievementStorageTests
{
    private const ulong First = 1UL;
    private const ulong Second = 2UL;

    [Fact]
    public async Task SecondConnectionOfOneCharacter_TakesOverFromTheFirst()
    {
        AchievementProbe probe = new();
        Guid ann = Guid.NewGuid();
        probe.Ledger.OnPlayerEntered(First, ann, "Ann", 101UL, power: 0UL);
        probe.Ledger.OnPlayerEntered(Second, ann, "Ann", 101UL, power: 0UL);
        probe.Sent.Clear();

        probe.Ledger.SelectTitle(First, string.Empty);
        probe.Ledger.OnPlayerLeft(First);
        probe.Ledger.Add(ann, AchievementCounter.MonsterKills, 10U);
        await probe.Storage.WaitForLoadsAsync();

        probe.Sent.Should().Equal(
            "notice 2 AchievementEarned kill_10",
            "status 2 Ok title=");
    }

    [Fact]
    public async Task RareAchievement_ReachesTheGuildOnce_AlsoAfterARestart()
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        AchievementStore store = db.Achievements;
        AchievementProbe probe = new(store, guild: new OneGuildmate(Second));
        Guid ann = Guid.NewGuid();
        probe.Ledger.OnPlayerEntered(First, ann, "Ann", 101UL, power: 0UL);
        probe.Ledger.Add(ann, AchievementCounter.MonsterKills, 999U);
        probe.Sent.Clear();

        probe.Ledger.Add(ann, AchievementCounter.MonsterKills);
        probe.Ledger.Add(ann, AchievementCounter.MonsterKills);
        await probe.Storage.FlushAsync();
        AchievementProbe restarted = new(store, guild: new OneGuildmate(Second));
        restarted.Ledger.OnPlayerEntered(First, ann, "Ann", 101UL, power: 0UL);
        restarted.Ledger.Add(ann, AchievementCounter.MonsterKills);

        probe.Sent.Should().Equal(
            "notice 1 AchievementEarned kill_1000",
            "notice 2 GuildAchievement Ann,kill_1000",
            "status 1 Ok title=");
        restarted.Notices.Should().BeEmpty();
    }

    private sealed class OneGuildmate(ulong mate) : IGuildChannel
    {
        public bool TryCollectGuildRecipients(ulong connectionId, List<ulong> output)
        {
            output.Add(mate);
            return true;
        }
    }
}
