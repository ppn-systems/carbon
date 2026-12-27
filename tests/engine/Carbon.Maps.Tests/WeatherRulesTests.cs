// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Contracts.Maps.Environment;
using Carbon.Maps.Weather;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>The weather of each period (ADR-091 D1, D2) and what <c>weather.json</c> rejects.</summary>
public sealed class WeatherRulesTests
{
    private const int Periods = 200_000;

    private const string Shipped = """
        {
          "version": 1, "periodSeconds": 600, "clearPercent": 65, "rainPercent": 25, "thunderPercent": 10,
          "rainFishingWaitMultiplier": 0.8, "rainMonsterDetectionMultiplier": 0.85,
          "lightningMeanSeconds": 45, "lightningDamageFraction": 0.15, "lightningSpreadTiles": 3
        }
        """;

    private static GameplayKey Key(byte label)
    {
        Span<byte> bytes = stackalloc byte[GameplayKey.SizeInBytes];
        bytes.Fill(label);
        return GameplayKey.FromBytes(bytes);
    }

    [Fact]
    public void Resolve_ManyPeriods_GivesTheSharesOfTheDecisionAndNeverTwoStormsInARow()
    {
        WeatherRules rules = WeatherRules.LoadFromJson(Shipped);
        int[] counts = new int[3];
        WeatherKind before = rules.Resolve(Key(7), -1);
        for (long period = 0; period < Periods; period++)
        {
            WeatherKind weather = rules.Resolve(Key(7), period);
            (before == WeatherKind.Thunder && weather == WeatherKind.Thunder).Should().BeFalse($"period {period} follows a storm");
            counts[(int)weather]++;
            before = weather;
        }

        (counts[(int)WeatherKind.Clear] / (double)Periods).Should().BeApproximately(0.65, 0.01);
        (counts[(int)WeatherKind.Rain] / (double)Periods).Should().BeApproximately(0.25, 0.01);
        (counts[(int)WeatherKind.Thunder] / (double)Periods).Should().BeApproximately(0.10, 0.01);
    }

    [Theory]
    [InlineData(0f, 22.5f)]
    [InlineData(0.25f, 33.75f)]
    [InlineData(0.5f, 45f)]
    [InlineData(0.75f, 56.25f)]
    public void StrikeIntervalSeconds_ADraw_IsHalfToOneAndAHalfTimesTheMean(float draw, float seconds) =>
        WeatherRules.LoadFromJson(Shipped).StrikeIntervalSeconds(draw).Should().Be(seconds);

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0.25f, 1.5f)]
    [InlineData(1f, 3f)]
    public void StrikeDistanceTiles_ADraw_SpreadsStrikesEvenlyOverTheCircle(float draw, float tiles) =>
        WeatherRules.LoadFromJson(Shipped).StrikeDistanceTiles(draw).Should().Be(tiles);

    [Theory]
    [InlineData(100f, 15f)]
    [InlineData(0f, 0f)]
    public void StrikeDamage_AMaximumOfHealth_TakesItsShare(float maxHealth, float damage) =>
        WeatherRules.LoadFromJson(Shipped).StrikeDamage(maxHealth).Should().BeApproximately(damage, 0.0001f);

    [Theory]
    [InlineData("\"thunderPercent\": 10", "\"thunderPercent\": 40", "thunderPercent")]
    [InlineData("\"periodSeconds\": 600", "\"periodSeconds\": 0", "periodSeconds")]
    [InlineData("\"rainFishingWaitMultiplier\": 0.8", "\"rainFishingWaitMultiplier\": 0", "rainFishingWaitMultiplier")]
    [InlineData("\"lightningDamageFraction\": 0.15", "\"lightningDamageFraction\": 1", "lightningDamageFraction")]
    [InlineData("\"version\": 1", "\"version\": 1, \"surprise\": 2", "malformed")]
    public void LoadFromJson_BrokenDocument_IsRejected(string find, string replace, string problem)
    {
        ArgumentNullException.ThrowIfNull(find);
        Shipped.Should().Contain(find);

        Action load = () => WeatherRules.LoadFromJson(Shipped.Replace(find, replace, StringComparison.Ordinal));

        load.Should().Throw<InvalidDataException>().WithMessage($"*{problem}*");
    }
}
