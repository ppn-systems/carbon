// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Entropy;
using Carbon.Progression.Characters;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class CriticalRollsTests
{
    private const ulong Tick = 100_000UL;

    private readonly ProgressionFixture _f = new();
    private readonly GameplayEntropy _entropy = TestGameplayEntropy.Create(3UL);
    private readonly CriticalRolls _rolls;

    public CriticalRollsTests() => _rolls = new CriticalRolls(TestClock.At(Tick), _entropy, _f.Derived);

    [Theory]
    [InlineData(0f, false)]
    [InlineData(1f, true)]
    public void Roll_AtAnEndOfTheChance_IsSettled(float chance, bool critical)
    {
        _f.Player.Stats = _f.Player.Stats with { CritChance = chance };

        _rolls.Roll(_f.Player).Should().Be(critical);
    }

    [Fact]
    public void Roll_EachTakesThePlayersNextNonceAndTheKeyOfTheTick()
    {
        _f.Player.Stats = _f.Player.Stats with { CritChance = 0.5f };
        uint before = _f.Player.CombatRollNonce;
        List<bool> rolled = [];
        List<bool> expected = [];

        for (uint i = 1; i <= 32U; i++)
        {
            rolled.Add(_rolls.Roll(_f.Player));
            _f.Player.CombatRollNonce.Should().Be(before + i);
            expected.Add(CombatRoll.Roll(
                0.5f, _entropy.KeyAt(Tick), CombatRoll.CriticalDomain, Tick, _f.Player.Session.PlayerNetworkId, before + i));
        }

        rolled.Should().Equal(expected);
        rolled.Should().Contain(true).And.Contain(false, "an even chance over 32 nonces gives both");
    }
}
