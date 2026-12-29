// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Primitives.Random;
using Carbon.Progression.Characters;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class CriticalRollsTests
{
    [Fact]
    public void RollCriticalHit_IsDeterministicAndBoundedByTheChance()
    {
        GameplayKey key = TestGameplayEntropy.Key(3UL);
        CombatRoll.Roll(0f, key, CombatRoll.CriticalDomain, 10UL, 900UL, 123U).Should().BeFalse();
        CombatRoll.Roll(1f, key, CombatRoll.CriticalDomain, 10UL, 900UL, 123U).Should().BeTrue();
        CombatRoll.Roll(0.5f, key, CombatRoll.CriticalDomain, 10UL, 900UL, 99U).Should().Be(CombatRoll.Roll(0.5f, key, CombatRoll.CriticalDomain, 10UL, 900UL, 99U));
    }
}
