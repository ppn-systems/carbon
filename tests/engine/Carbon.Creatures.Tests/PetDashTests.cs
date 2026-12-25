// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Creatures.Pets;
using FluentAssertions;
using Xunit;

namespace Carbon.Creatures.Tests;

public sealed class PetDashTests
{
    private const int Rate = 30;
    private const uint LongWalk = 30 * 60;

    [Theory]
    [InlineData(0U)]
    [InlineData(1U)]
    [InlineData(59U)]
    public void Ahead_OwnerNotYetWalkingAWhile_StaysAtTheHeel(uint walked) =>
        Enumerable.Range(0, Rate * 600).Should().OnlyContain(tick => PetDash.Ahead(7UL, (ulong)tick, walked, Rate) == 0f);

    [Theory]
    [InlineData(7UL)]
    [InlineData(8UL)]
    [InlineData(90_001UL)]
    public void Ahead_OwnerWalking_RunsNowAndThenForOneAndAHalfSecondsAndNeverPast64(ulong pet)
    {
        float[] ahead = [.. Enumerable.Range(0, Rate * 600).Select(tick => PetDash.Ahead(pet, (ulong)tick, LongWalk, Rate))];

        ahead.Should().OnlyContain(px => px == 0f || (px >= PetHabits.DashShortestPixels && px <= PetHabits.DashPixels));
        int runs = 0;
        int length = 0;
        for (int i = 0; i < ahead.Length; i++)
        {
            if (ahead[i] > 0f)
            {
                length++;
            }
            else if (length > 0)
            {
                // Two runs may meet at a slot's edge.
                length.Should().BeOneOf(45, 90);
                runs += length / 45;
                length = 0;
            }
        }

        runs.Should().BeInRange(30, 70, "about every other slot of six seconds, over ten minutes");
    }

    [Fact]
    public void Ahead_TwoPets_DoNotRunTogether() =>
        Enumerable.Range(0, Rate * 120)
            .Count(tick => (PetDash.Ahead(7UL, (ulong)tick, LongWalk, Rate) > 0f) != (PetDash.Ahead(8UL, (ulong)tick, LongWalk, Rate) > 0f))
            .Should().BeGreaterThan(Rate * 5);
}
