// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Achievements;
using Carbon.Contracts.Adventures.Achievements.C2S;
using Carbon.Contracts.Adventures.Achievements.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contracts of achievements and titles (ADR-108 D6).</summary>
public sealed class AchievementPacketTests
{
    [Fact]
    public void SelectTitle_RoundTrips()
    {
        using SelectTitle sent = new() { TitleId = "angler" };
        using SelectTitle copy = SelectTitle.Deserialize(sent.Serialize());

        Assert.Equal("angler", copy.TitleId);
    }

    [Fact]
    public void Status_RoundTrips()
    {
        using AchievementsChangedEvent sent = new()
        {
            Result = AchievementResult.NotEarned,
            TitleId = "slayer",
            Counters = [1U, 0U, 300U],
            EarnedIds = ["kill_10", "kill_100"],
        };
        using AchievementsChangedEvent copy = AchievementsChangedEvent.Deserialize(sent.Serialize());

        Assert.Equal(AchievementResult.NotEarned, copy.Result);
        Assert.Equal("slayer", copy.TitleId);
        Assert.Equal([1U, 0U, 300U], copy.Counters);
        Assert.Equal(["kill_10", "kill_100"], copy.EarnedIds);
    }

    [Fact]
    public void Titles_RoundTrip()
    {
        using PlayerTitlesChangedEvent sent = new()
        {
            Replace = true,
            Titles = [new() { Name = "Ann", TitleId = "slayer" }, new() { Name = "Bob", TitleId = string.Empty }],
        };
        using PlayerTitlesChangedEvent copy = PlayerTitlesChangedEvent.Deserialize(sent.Serialize());

        Assert.True(copy.Replace);
        Assert.Equal(sent.Titles, copy.Titles);
    }
}
