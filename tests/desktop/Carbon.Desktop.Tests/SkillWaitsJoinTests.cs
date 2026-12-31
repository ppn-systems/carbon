// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Threading;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Player.Combat;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// How the waits of skills the server tells are joined with the ones the client predicted (prompt 326): the cast's grace
/// running or not, the shared lock told or not, and a potion's wait longer or shorter than the client's own.
/// </summary>
public sealed class SkillWaitsJoinTests
{
    private const ushort Cast = 3;
    private const ushort Told = 4;
    private const float ToldPotion = 6f;

    [Theory]
    [InlineData(true, true, 10f)]
    [InlineData(true, true, 3f)]
    [InlineData(true, false, 10f)]
    [InlineData(true, false, 3f)]
    [InlineData(false, true, 10f)]
    [InlineData(false, true, 3f)]
    [InlineData(false, false, 10f)]
    [InlineData(false, false, 3f)]
    public void Told_JoinsWhatWasPredicted(bool graceRunning, bool lockTold, float drunk)
    {
        LocalPlayerState hero = new(new Lock());
        SkillWaits waits = hero.Waits;
        waits.Predict(Cast, cooldownSeconds: 5f, lockSeconds: 1f);
        float passed = graceRunning ? 0.125f : 0.5f;
        waits.Tick(passed);
        waits.Cooldowns[ItemUseRules.PotionWaitId] = drunk;

        ushort[] ids = [Told, ItemUseRules.PotionWaitId, AbilityInputEncoding.ActionLockCooldownId];
        float[] seconds = [2f, ToldPotion, 0.25f];
        int told = lockTold ? 3 : 2;
        using PlayerStatsChangedEvent stats = new()
        {
            Cooldowns = ids.Zip(seconds, static (id, left) => new SkillCooldownWire { SkillId = id, RemainingSeconds = left }).Take(told).ToArray(),
        };
        _ = hero.ApplyStatsSync(stats);

        waits.Cooldowns[Told].Should().Be(2f);
        waits.Cooldowns[ItemUseRules.PotionWaitId].Should().Be(float.Max(drunk, ToldPotion));

        // A cast not yet told is kept only while its grace runs and the server has not acknowledged a cast.
        waits.Cooldowns.ContainsKey(Cast).Should().Be(graceRunning && !lockTold);
        if (graceRunning && !lockTold)
        {
            waits.Cooldowns[Cast].Should().Be(5f - passed);
        }

        (float remaining, float full) = lockTold ? (0.25f, 1f) : graceRunning ? (1f - passed, 1f) : (0f, 0f);
        waits.LockRemaining.Should().Be(remaining);
        waits.LockDuration.Should().Be(full);
    }

    [Fact]
    public void Forget_AfterAPredictedCast_EndsItsGrace()
    {
        LocalPlayerState hero = new(new Lock());
        hero.Waits.Predict(Cast, 5f, 0.5f);

        hero.Waits.Forget();

        hero.Waits.InGrace.Should().BeFalse("a way into a world forgets the cast of the one before");
    }
}
