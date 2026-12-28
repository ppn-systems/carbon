// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Days;
using Carbon.Maps.Days;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>ADR-200 D5, D7: who may sleep until dawn, and how long that night still is.</summary>
public sealed class NightSleepRulesTests
{
    private static readonly SleepCircumstances s_fine = new(
        LiesInBed: true, Hour: 22f, IsAlone: true, IsBloodMoon: false, IsTimeFrozen: false, IsHunted: false);

    [Theory]
    [InlineData(18.9f, NightSleepState.None)]
    [InlineData(19f, NightSleepState.Offered)]
    [InlineData(0f, NightSleepState.Offered)]
    [InlineData(4.99f, NightSleepState.Offered)]
    [InlineData(5f, NightSleepState.None)]
    [InlineData(12f, NightSleepState.None)]
    public void OfferOf_IsMadeFromSevenToFive(float hour, NightSleepState offer) =>
        NightSleepRules.OfferOf(s_fine with { Hour = hour }).Should().Be(offer);

    [Fact]
    public void OfferOf_OutOfBed_SaysNothing() =>
        NightSleepRules.OfferOf(s_fine with { LiesInBed = false, IsHunted = true }).Should().Be(NightSleepState.None);

    [Fact]
    public void OfferOf_EveryReasonAgainst_IsNamed()
    {
        NightSleepRules.OfferOf(s_fine with { IsAlone = false }).Should().Be(NightSleepState.OthersHere);
        NightSleepRules.OfferOf(s_fine with { IsBloodMoon = true }).Should().Be(NightSleepState.BloodMoon);
        NightSleepRules.OfferOf(s_fine with { IsTimeFrozen = true }).Should().Be(NightSleepState.TimeFrozen);
        NightSleepRules.OfferOf(s_fine with { IsHunted = true }).Should().Be(NightSleepState.Hunted);
    }

    [Theory]
    [InlineData(22f, 200f)]
    [InlineData(19f, 275f)]
    [InlineData(2f, 100f)]
    [InlineData(6f, 600f)]
    public void SecondsUntilWake_RunsToSixInTheMorning(float hour, float seconds)
    {
        NightSleepRules.SecondsUntilWake(hour).Should().BeApproximately(seconds, 0.001f);
        NightSleepRules.TicksUntilWake(hour, 30).Should().Be((long)(seconds * 30f));
    }
}
