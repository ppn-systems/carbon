// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps;
using Carbon.Maps.Generators;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class LunarProgressionTests
{
    private const ushort TickRate = 30;
    private const ulong TicksPerDay = (ulong)(WorldProgression.DefaultDayLengthSeconds * TickRate);
    private const ulong TicksPerHour = TicksPerDay / 24UL;

    [Fact]
    public void ComputeDayNumber_AdvancesAtMidnight()
    {
        // Boot starts at 10:00 on Day 1.
        WorldProgression.ComputeDayNumber(0UL, 0L, TickRate).Should().Be(1);
        // +13h => 23:00 on Day 1.
        WorldProgression.ComputeDayNumber(TicksPerHour * 13UL, 0L, TickRate).Should().Be(1);
        // +14h => 00:00 on Day 2.
        WorldProgression.ComputeDayNumber(TicksPerHour * 14UL, 0L, TickRate).Should().Be(2);
    }

    [Fact]
    public void ComputeLunarDayIndex_RollsAtNoonSoNightStaysConsistent()
    {
        // Day 1 at 10:00 -> lunar index 0 (FullMoon).
        int day1Morning = WorldProgression.ComputeLunarDayIndex(0UL, 0L, TickRate);
        // Day 1 at 23:00 (+13h) -> still 0.
        int day1Midnight = WorldProgression.ComputeLunarDayIndex(TicksPerHour * 13UL, 0L, TickRate);
        // Day 2 at 04:00 (+18h) -> still 0!
        int day2Predawn = WorldProgression.ComputeLunarDayIndex(TicksPerHour * 18UL, 0L, TickRate);
        // Day 2 at 11:00 (+25h) -> still 0!
        int day2Forenoon = WorldProgression.ComputeLunarDayIndex(TicksPerHour * 25UL, 0L, TickRate);
        // Day 2 at 12:00 (+26h) -> rolls over to lunar index 1 (WaningGibbous).
        int day2Noon = WorldProgression.ComputeLunarDayIndex(TicksPerHour * 26UL, 0L, TickRate);

        day1Morning.Should().Be(0);
        day1Midnight.Should().Be(0);
        day2Predawn.Should().Be(0);
        day2Forenoon.Should().Be(0);
        day2Noon.Should().Be(1);
    }

    [Fact]
    public void ComputeMoonPhaseAndIllumination_CyclesThroughAllEightPhases()
    {
        WorldProgression.ComputeMoonPhase(0).Should().Be(MoonPhase.FullMoon);
        WorldProgression.GetMoonIllumination(MoonPhase.FullMoon).Should().Be(1f);

        WorldProgression.ComputeMoonPhase(4).Should().Be(MoonPhase.NewMoon);
        WorldProgression.GetMoonIllumination(MoonPhase.NewMoon).Should().Be(0f);

        WorldProgression.ComputeMoonPhase(8).Should().Be(MoonPhase.FullMoon);
        WorldProgression.GetMoonIllumination(MoonPhase.FirstQuarter).Should().Be(0.50f);
        WorldProgression.GetMoonIllumination(MoonPhase.WaxingCrescent).Should().Be(0.25f);
    }

    [Fact]
    public void ComputeTimeOffsetTicksForHour_DayPreservingOverload_KeepsCurrentCalendarDay()
    {
        // Advance to Day 4 at 10:00 (+72h).
        ulong day4Ticks = TicksPerDay * 3UL;
        WorldProgression.ComputeDayNumber(day4Ticks, 0L, TickRate).Should().Be(4);

        long offset = WorldProgression.ComputeTimeOffsetTicksForHour(21f, day4Ticks, 0L, TickRate);

        WorldProgression.ComputeTimeOfDayHours(day4Ticks, offset, isTimeFrozen: false, frozenHour: 0f, TickRate)
            .Should().BeApproximately(21f, 0.01f);
        WorldProgression.ComputeDayNumber(day4Ticks, offset, TickRate).Should().Be(4);
    }
}
