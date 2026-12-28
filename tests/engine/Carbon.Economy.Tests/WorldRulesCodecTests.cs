// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Contracts.Common.Seasons;
using Carbon.Economy.Rules;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>The words <c>world.ini</c> and the launcher keep the rules of a world in (ADR-202 D1).</summary>
public sealed class WorldRulesCodecTests
{
    [Fact]
    public void Write_OfEveryRulesThereAre_IsReadBack()
    {
        SeasonKind?[] festivals = [null, .. Enum.GetValues<SeasonKind>().Cast<SeasonKind?>()];
        List<WorldRules> every =
        [
            .. from difficulty in Enum.GetValues<Difficulty>()
               from power in WorldRules.PowerRates
               from growth in WorldRules.GrowthRates
               from training in WorldRules.TrainingRates
               from festival in festivals
               select new WorldRules
               {
                   Difficulty = difficulty,
                   PowerRate = power,
                   GrowthRate = growth,
                   TrainingRate = training,
                   Festival = festival,
               },
        ];

        foreach (WorldRules rules in every)
        {
            Dictionary<string, string> words = WorldRulesCodec.Write(rules).ToDictionary(pair => pair.Key, pair => pair.Value);

            WorldRulesCodec.TryRead(words.GetValueOrDefault, out WorldRules read, out _).Should().BeTrue();

            read.Should().Be(rules);
        }
    }

    [Fact]
    public void TryRead_NoWords_GivesTheStandardRules()
    {
        WorldRulesCodec.TryRead(static _ => null, out WorldRules rules, out _).Should().BeTrue();

        rules.Should().Be(WorldRules.Standard);
    }

    [Theory]
    [InlineData(WorldRulesCodec.DifficultyKey, "nightmare")]
    [InlineData(WorldRulesCodec.DifficultyKey, "2")]
    [InlineData(WorldRulesCodec.PowerRateKey, "3")]
    [InlineData(WorldRulesCodec.GrowthRateKey, "5")]
    [InlineData(WorldRulesCodec.TrainingRateKey, "0")]
    [InlineData(WorldRulesCodec.TrainingRateKey, "fast")]
    [InlineData(WorldRulesCodec.FestivalKey, "easter")]
    public void TryRead_AWordThatIsNotOnItsList_IsRefused(string key, string word)
    {
        bool read = WorldRulesCodec.TryRead(asked => asked == key ? word : null, out WorldRules rules, out WorldRuleRefusal refusal);

        read.Should().BeFalse();
        rules.Should().Be(WorldRules.Standard);
        refusal.Key.Should().Be(key);
        refusal.Offered.Should().NotBeEmpty();
    }

    [Fact]
    public void WorldRules_ARateThatIsNotOffered_Throws()
    {
        Action act = static () => _ = new WorldRules { PowerRate = 4 };

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
