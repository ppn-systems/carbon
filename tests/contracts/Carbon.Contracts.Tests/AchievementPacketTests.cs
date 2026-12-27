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
    public void Command_RoundTrips()
    {
        using AchievementCommand sent = new() { Action = AchievementAction.SelectTitle, TitleId = "angler" };
        using AchievementCommand copy = AchievementCommand.Deserialize(sent.Serialize());

        Assert.Equal(AchievementAction.SelectTitle, copy.Action);
        Assert.Equal("angler", copy.TitleId);
    }

    [Fact]
    public void Status_RoundTrips()
    {
        using AchievementsChangedEvent sent = new()
        {
            IsReply = true,
            Result = AchievementResult.NotEarned,
            TitleId = "slayer",
            Counters = [1U, 0U, 300U],
            EarnedIds = ["kill_10", "kill_100"],
        };
        using AchievementsChangedEvent copy = AchievementsChangedEvent.Deserialize(sent.Serialize());

        Assert.True(copy.IsReply);
        Assert.Equal(AchievementResult.NotEarned, copy.Result);
        Assert.Equal("slayer", copy.TitleId);
        Assert.Equal([1U, 0U, 300U], copy.Counters);
        Assert.Equal(["kill_10", "kill_100"], copy.EarnedIds);
    }

    [Fact]
    public void Titles_RoundTrip()
    {
        using PlayerTitlesChangedEvent sent = new() { Replace = true, Names = ["Ann", "Bob"], TitleIds = ["slayer", string.Empty] };
        using PlayerTitlesChangedEvent copy = PlayerTitlesChangedEvent.Deserialize(sent.Serialize());

        Assert.True(copy.Replace);
        Assert.Equal(["Ann", "Bob"], copy.Names);
        Assert.Equal(["slayer", string.Empty], copy.TitleIds);
    }
}
