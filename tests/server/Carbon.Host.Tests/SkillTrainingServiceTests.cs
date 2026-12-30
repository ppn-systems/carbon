// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence.Identity;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Identity.Characters;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-021: which next rank of a skill may be trained, and what it costs.</summary>
public sealed class SkillTrainingServiceTests
{
    // Whirlwind (tier 1) asks 2,000 Power and 10,000 Potential for rank 1; Earthshatter (tier 3) five times as much.
    [Theory]
    [InlineData(1, 0, 2_000UL, 10_000UL, false, 1, OpStatus.Ok)]
    [InlineData(1, 0, 1_999UL, 10_000UL, false, 1, OpStatus.Forbidden)]
    [InlineData(1, 0, 2_000UL, 9_999UL, false, 1, OpStatus.Conflict)]
    [InlineData(1, 0, 1_999UL, 9_999UL, false, 1, OpStatus.Forbidden)]
    [InlineData(1, 0, 1UL, 0UL, true, 1, OpStatus.Ok)]
    [InlineData(1, 0, 2_000UL, 10_000UL, false, 2, OpStatus.Forbidden)]
    [InlineData(1, 1, 49_999UL, 100_000UL, false, 1, OpStatus.Forbidden)]
    [InlineData(1, 1, 50_000UL, 100_000UL, false, 1, OpStatus.Ok)]
    [InlineData(1, 1, 50_000UL, 100_000UL, false, 2, OpStatus.Ok)]
    [InlineData(1, 7, 800_000_000_000UL, 800_000_000_000UL, false, 1, OpStatus.Conflict)]
    [InlineData(1, 7, 1UL, 0UL, true, 1, OpStatus.Conflict)]
    [InlineData(4, 0, 9_999UL, 50_000UL, false, 1, OpStatus.Forbidden)]
    [InlineData(4, 0, 10_000UL, 49_999UL, false, 1, OpStatus.Conflict)]
    [InlineData(4, 0, 10_000UL, 50_000UL, false, 1, OpStatus.Ok)]
    [InlineData(999, 0, 10_000UL, 50_000UL, false, 1, OpStatus.Invalid)]
    public void TryStartSkillTraining_ForTheNextRank_AnswersAsTheTable(
        int skill, int rank, ulong power, ulong potential, bool creative, int race, OpStatus expected)
    {
        ProgressionFixture f = new(power: power, potential: potential);
        CharacterRecord record = f.Player.SourceCharacter;
        f.Player.SourceCharacter = record with
        {
            Look = new CharacterLook((ushort)race, 0, []),
            Flags = creative ? record.Flags | CharacterTraits.CreativeMode : record.Flags,
        };
        if (rank > 0)
        {
            f.Player.Progression.SetSkillRank((ushort)skill, (byte)rank);
        }

        f.Training.TryStartSkillTraining(f.Player, (ushort)skill, 1_000L).Should().Be(expected);

        f.Player.Progression.IsTrainingSkill.Should().Be(expected == OpStatus.Ok);
        ulong paid = expected != OpStatus.Ok || creative ? 0UL : (skill, rank) switch { (1, 0) => 10_000UL, (1, 1) => 100_000UL, _ => 50_000UL };
        f.Player.Potential.Should().Be(potential - paid);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void TryStartSkillTraining_WhileAnySkillIsInTraining_IsRefused(int skill)
    {
        ProgressionFixture f = new(power: 1_000_000UL, potential: 1_000_000UL);
        f.Training.TryStartSkillTraining(f.Player, 1, 1_000L).Should().Be(OpStatus.Ok);

        f.Training.TryStartSkillTraining(f.Player, (ushort)skill, 2_000L).Should().Be(OpStatus.Conflict);
    }
}
