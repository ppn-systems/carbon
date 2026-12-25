// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Economy.LuckyWheel;
using Carbon.Items.LuckyWheel;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>
/// Server-only drop-weight validation and keyed probability distribution tests for
/// <see cref="LuckyWheelOddsTable"/> and <see cref="LuckyWheelRoller"/> (ADR-026, ADR-082).
/// </summary>
public sealed class LuckyWheelOddsTests
{
    [Fact]
    public void Roller_KeyedDistribution_MatchesServerOnlyWeightsAndRemainsDeterministic()
    {
        LuckyWheelTable wheel = LuckyWheelTable.LoadFromJson(ShippedConfig.Read("lucky_wheel.json"), ShippedConfig.Items);
        LuckyWheelOddsTable odds = LuckyWheelOddsTable.LoadFromJson(ShippedConfig.Read("lucky_wheel_odds.json"), wheel);

        GameplayKey keyA = TestGameplayKeys.Key(0xA11CE5UL);
        GameplayKey keyB = TestGameplayKeys.Key(0xB0B999UL);

        DeterministicRandom stream1 = LuckyWheelRoller.CreateRandom(in keyA, tick: 42UL, ownerId: 1001UL, spinNonce: 7UL);
        DeterministicRandom stream2 = LuckyWheelRoller.CreateRandom(in keyA, tick: 42UL, ownerId: 1001UL, spinNonce: 7UL);
        DeterministicRandom streamOther = LuckyWheelRoller.CreateRandom(in keyB, tick: 42UL, ownerId: 1001UL, spinNonce: 7UL);

        bool diverged = false;
        for (int i = 0; i < 16; i++)
        {
            LuckyWheelWedge w1 = LuckyWheelRoller.Roll(wheel, odds, ref stream1);
            LuckyWheelWedge w2 = LuckyWheelRoller.Roll(wheel, odds, ref stream2);
            LuckyWheelWedge wOther = LuckyWheelRoller.Roll(wheel, odds, ref streamOther);
            w1.Index.Should().Be(w2.Index, "identical GameplayKey + tick + owner + nonce must reproduce identical rolls");
            diverged |= w1.Index != wOther.Index;
        }

        diverged.Should().BeTrue("distinct server secret keys must diverge");

        const int Samples = 120_000;
        int[] hits = new int[wheel.Wedges.Length];
        DeterministicRandom sampleStream = LuckyWheelRoller.CreateRandom(in keyA, tick: 999UL, ownerId: 77UL, spinNonce: 1UL);
        for (int s = 0; s < Samples; s++)
        {
            LuckyWheelWedge rolled = LuckyWheelRoller.Roll(wheel, odds, ref sampleStream);
            hits[rolled.Index]++;
        }

        for (int i = 0; i < wheel.Wedges.Length; i++)
        {
            hits[i].Should().BePositive($"wedge #{i} ({wheel.Wedges[i].Code}) must be reachable");
            double expectedShare = (double)odds.GetWeight(i) / odds.TotalWeight;
            double observedShare = hits[i] / (double)Samples;
            observedShare.Should().BeApproximately(expectedShare, 0.008, $"wedge '{wheel.Wedges[i].Code}' frequency must match server weight");
        }
    }

    [Theory]
    [InlineData("""{"version":1,"wedges":[{"code":"greater_health_pack","weight":100}]}""", "16 wedges")]
    [InlineData("""
        {"version":1,"wedges":[
          {"code":"unknown_wedge","weight":100},{"code":"gold_pouch","weight":100},
          {"code":"dungeon_ward_pack","weight":100},{"code":"forge_ward_bundle","weight":100},
          {"code":"minor_enchant_bundle","weight":100},{"code":"ember_tonic_pair","weight":100},
          {"code":"rough_gem_cluster","weight":100},{"code":"cleansing_scroll_pair","weight":100},
          {"code":"reroll_scroll_pair","weight":100},{"code":"blessed_forge_pair","weight":100},
          {"code":"greater_enchant_scroll","weight":100},{"code":"emberite_ingot_trio","weight":100},
          {"code":"diamond_chest","weight":100},{"code":"marrow_cleansing_prize","weight":100},
          {"code":"starfall_ingot_jackpot","weight":100},{"code":"ancient_enchant_jackpot","weight":100}]}
        """, "unknown_wedge")]
    [InlineData("""
        {"version":1,"wedges":[
          {"code":"greater_health_pack","weight":0},{"code":"gold_pouch","weight":100},
          {"code":"dungeon_ward_pack","weight":100},{"code":"forge_ward_bundle","weight":100},
          {"code":"minor_enchant_bundle","weight":100},{"code":"ember_tonic_pair","weight":100},
          {"code":"rough_gem_cluster","weight":100},{"code":"cleansing_scroll_pair","weight":100},
          {"code":"reroll_scroll_pair","weight":100},{"code":"blessed_forge_pair","weight":100},
          {"code":"greater_enchant_scroll","weight":100},{"code":"emberite_ingot_trio","weight":100},
          {"code":"diamond_chest","weight":100},{"code":"marrow_cleansing_prize","weight":100},
          {"code":"starfall_ingot_jackpot","weight":100},{"code":"ancient_enchant_jackpot","weight":100}]}
        """, "positive weight")]
    public void LoadFromJson_MismatchedOrNonPositiveWeights_FailLoudly(string oddsJson, string expectedMessagePart)
    {
        LuckyWheelTable wheel = LuckyWheelTable.LoadFromJson(ShippedConfig.Read("lucky_wheel.json"), ShippedConfig.Items);
        Action act = () => LuckyWheelOddsTable.LoadFromJson(oddsJson, wheel);
        act.Should().Throw<InvalidDataException>().WithMessage($"*{expectedMessagePart}*");
    }
}
