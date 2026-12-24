// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Actions;
using Carbon.Application.World.Combat;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// The balance simulator (tools/balance-sim) may not reference server code, so it mirrors two server combat rules.
/// These tests pin them: change a value here only together with <c>CombatModel</c> and <c>BalanceProfile</c>.
/// </summary>
public sealed class BalanceSimMirrorTests
{
    [Fact]
    public void ExecuteHealthFraction_MatchesBalanceSimMirror() =>
        EnchantStrikeHooks.ExecuteHealthFraction.Should().Be(0.25f, "CombatModel.ExecuteHealthFraction mirrors it");

    [Fact]
    public void GetAttackCooldownTicks_At30Hz_MatchesBalanceSimSwing()
    {
        float ticks = PlayerActionService.GetAttackCooldownTicks(30, 1f);

        (ticks / 30d).Should().Be(0.5d, "BalanceProfile.BaseSwingSeconds mirrors the base swing at the 30 Hz tick rate");
    }
}
