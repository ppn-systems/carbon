// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Text.Json.Nodes;
using FluentAssertions;
using Xunit;

namespace Carbon.BalanceSim.Tests;

/// <summary>A skill in training goes on while the player is away.</summary>
public sealed class TrainingCalendarTests
{
    private const int SevenDays = 7 * 24 * 3600;

    [Fact]
    public void Advance_ARankOfSevenDays_IsTrainedAfterAWeekOfPlayNotAWeekAtTheKeys()
    {
        BalanceContent content = EditedConfig.Load("progression.json", json =>
        {
            foreach (JsonNode? rank in json["skillTraining"]!["ranks"]!.AsArray())
            {
                rank!["durationSeconds"] = SevenDays;
            }
        });
        ProgressionSimulator player = new(content, BalanceProfile.Fast);
        CharacterState state = player.State;
        state.Hero.Power = 1_000_000_000UL;
        state.Hero.Potential = 1_000_000_000UL;
        Training training = new(BalanceProfile.Fast, content.Progression, state);
        double week = BalanceProfile.Fast.HoursPerWeek * 3600d;

        training.Advance();
        state.Seconds = week - 1d;
        training.Advance();
        int before = training.SkillsTrained;
        state.Seconds = week;
        training.Advance();

        before.Should().Be(0);
        training.SkillsTrained.Should().Be(1);
    }
}
