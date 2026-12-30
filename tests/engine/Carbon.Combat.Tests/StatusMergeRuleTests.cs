// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Combat.Components;
using Carbon.Combat.Statuses;
using Carbon.Simulation.ECS;
using FluentAssertions;
using Xunit;

namespace Carbon.Combat.Tests;

/// <summary>The merge of a repeated application (ADR-036 D3), by stacking, level, strength and time.</summary>
public sealed class StatusMergeRuleTests
{
    private static readonly Entity s_first = new(1, 1);
    private static readonly Entity s_second = new(2, 1);

    // The running effect is level 2, speed 0.6, 100 ticks left. The new one comes from a second caster.
    [Theory]
    [InlineData(StatusStacking.Refresh, 1, 0.6f, 200U, false, 2, 100U, false, 1)]
    [InlineData(StatusStacking.Refresh, 2, 0.6f, 50U, true, 2, 50U, true, 1)]
    [InlineData(StatusStacking.Refresh, 3, 0.9f, 50U, true, 3, 50U, true, 1)]
    [InlineData(StatusStacking.Strongest, 1, 0.1f, 200U, false, 2, 100U, false, 1)]
    [InlineData(StatusStacking.Strongest, 3, 0.9f, 50U, true, 3, 50U, true, 1)]
    [InlineData(StatusStacking.Strongest, 2, 0.4f, 50U, true, 2, 50U, true, 1)]
    [InlineData(StatusStacking.Strongest, 2, 0.8f, 200U, false, 2, 100U, false, 1)]
    [InlineData(StatusStacking.Strongest, 2, 0.6f, 100U, false, 2, 100U, false, 1)]
    [InlineData(StatusStacking.Strongest, 2, 0.6f, 200U, true, 2, 200U, false, 1)]
    [InlineData(StatusStacking.Stack, 1, 0.9f, 200U, true, 2, 200U, false, 2)]
    [InlineData(StatusStacking.Stack, 2, 0.9f, 50U, true, 2, 100U, true, 2)]
    [InlineData(StatusStacking.Stack, 3, 0.9f, 50U, true, 3, 100U, true, 2)]
    public void TryMerge_ByStackingLevelStrengthAndTime_KeepsWhatTheRuleSays(
        StatusStacking stacking, int level, float speed, uint ticks, bool changed, int keptLevel, uint keptTicks, bool secondWins, int stacks)
    {
        ActiveStatusEffect current = Effect(stacking, 2, 0.6f, 100U, s_first);
        ActiveStatusEffect incoming = Effect(stacking, (byte)level, speed, ticks, s_second);

        StatusMergeRule.TryMerge(in current, in incoming, out ActiveStatusEffect merged).Should().Be(changed);

        (merged.Values.Level, merged.Time.RemainingTicks, merged.Stacks).Should().Be(((byte)keptLevel, keptTicks, (byte)stacks));
        ActiveStatusEffect winner = secondWins ? incoming : current;
        merged.Values.Should().Be(winner.Values, "the winning application's values move whole");
        merged.Origin.Should().Be(winner.Origin, "with its caster, source and pulse cap");
    }

    [Fact]
    public void TryMerge_StacksAtTheCap_StayAtTheCap()
    {
        ActiveStatusEffect current = Effect(StatusStacking.Stack, 1, 1f, 100U, s_first) with { Stacks = 3 };
        ActiveStatusEffect incoming = Effect(StatusStacking.Stack, 1, 1f, 100U, s_second) with { Stacks = 2 };

        StatusMergeRule.TryMerge(in current, in incoming, out ActiveStatusEffect merged).Should().BeTrue();

        merged.Stacks.Should().Be(3);
    }

    private static ActiveStatusEffect Effect(StatusStacking stacking, byte level, float speed, uint ticks, Entity caster) =>
        new(
            7U,
            stacking,
            3,
            new StatusEffectValues(
                level, CrowdControlMask.Slowed, new StatusModifiers(speed, 1f, 1f, 1f, 1f), default, false, default),
            new StatusOrigin(caster, StatusSource.Monster, (ushort)caster.Id, caster.Id),
            new StatusTimer(ticks, ticks, 0U));
}
