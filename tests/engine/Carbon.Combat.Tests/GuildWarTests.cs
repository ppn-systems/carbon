// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Combat.War;
using FluentAssertions;
using Xunit;

namespace Carbon.Combat.Tests;

/// <summary>The numbers and the score of a guild war (ADR-097 D2, D4, D7).</summary>
public sealed class GuildWarTests
{
    private const int TickRate = 30;

    [Theory]
    [InlineData(2, 10, 0, 0)]
    [InlineData(10, 2, 0, 0)]
    [InlineData(3, 3, 3, 3)]
    [InlineData(3, 10, 3, 4)]
    [InlineData(10, 7, 8, 7)]
    [InlineData(14, 14, 10, 10)]
    public void FieldedSizes_KeepsThreeToTen_AndTheBiggerSideOneMoreAtMost(int first, int second, int expectedFirst, int expectedSecond) =>
        GuildWarRules.FieldedSizes(first, second).Should().Be((expectedFirst, expectedSecond));

    [Theory]
    [InlineData(0, true)]
    [InlineData(1_000_000 - 86_400, true)]
    [InlineData(1_000_000 - 86_399, false)]
    public void HasWaited_NeedsTwentyFourHoursInTheGuild(long joined, bool expected) =>
        GuildWarRules.HasWaited(joined, 1_000_000L).Should().Be(expected);

    [Theory]
    [InlineData(600, 100, 0, false, 20)]
    [InlineData(100, 600, 0, false, 5)]
    [InlineData(200, 200, 0, false, 5)]
    [InlineData(600, 100, 2, false, 20)]
    [InlineData(600, 100, 3, false, 0)]
    [InlineData(600, 100, 0, true, 0)]
    public void Renown_WinTwentyLossFive_ThreeADay_OnceAgainstTheSameGuild(int own, int enemy, int scoredToday, bool met, int expected) =>
        GuildWarRules.Renown(own, enemy, scoredToday, met).Should().Be(expected);

    [Fact]
    public void Scoreboard_AFlagIsTakenAfterFiveSecondsAlone_AndPaysOnePointEveryFiveSeconds()
    {
        GuildWarScoreboard board = new();
        for (int i = 0; i < (5 * TickRate) - 1; i++)
        {
            _ = board.StepFlag(0, 1, 0, TickRate);
        }

        board.Owner(0).Should().Be(-1, "one tick short");
        _ = board.StepFlag(0, 1, 0, TickRate);
        board.Owner(0).Should().Be(0);

        for (int i = 0; i < 15 * TickRate; i++)
        {
            board.StepPoints(TickRate);
        }

        board.Score(0).Should().Be(3);
        board.Score(1).Should().Be(0);
    }

    [Fact]
    public void Scoreboard_AContestedFlag_IsNotTaken_AndTheHolderKeepsIt()
    {
        GuildWarScoreboard board = new();
        for (int i = 0; i < 4 * TickRate; i++)
        {
            _ = board.StepFlag(1, 0, 2, TickRate);
        }

        _ = board.StepFlag(1, 1, 2, TickRate);
        for (int i = 0; i < 4 * TickRate; i++)
        {
            _ = board.StepFlag(1, 0, 2, TickRate);
        }

        board.Owner(1).Should().Be(-1, "the contest started the count again");
        for (int i = 0; i < TickRate; i++)
        {
            _ = board.StepFlag(1, 0, 2, TickRate);
        }

        board.Owner(1).Should().Be(1);
        for (int i = 0; i < 30 * TickRate; i++)
        {
            _ = board.StepFlag(1, 3, 1, TickRate);
        }

        board.Owner(1).Should().Be(1, "a contested flag does not change hands");
    }

    [Fact]
    public void Scoreboard_ADownPaysFive_AndSixHundredDecides()
    {
        GuildWarScoreboard board = new();
        for (int i = 0; i < 119; i++)
        {
            board.AddDown(1);
        }

        board.Score(1).Should().Be(595);
        board.IsDecided.Should().BeFalse();
        board.AddDown(1);
        board.IsDecided.Should().BeTrue();
    }
}
