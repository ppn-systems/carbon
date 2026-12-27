// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Vitals.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>ADR-036 D4: the effect level travels in <c>StatusEffectsChangedEvent</c> and in the pulse <c>CombatHitEvent</c>.</summary>
public sealed class StatusEffectLevelPacketTests
{
    [Fact]
    public void StatusEffectsChangedEvent_RoundTrip_KeepsTheLevelOfEveryEntry()
    {
        using StatusEffectsChangedEvent sync = new()
        {
            EffectIds = new ushort[] { 1, 2 },
            Stacks = new byte[] { 2, 1 },
            RemainingMs = new uint[] { 8000U, 2500U },
            DurationMs = new uint[] { 10_000U, 3000U },
            Magnitudes = new float[] { 6f, 0.4f },
            SourceKinds = new byte[] { 1, 1 },
            SourceIds = new ushort[] { 104, 101 },
            Levels = new byte[] { 3, 255 },
        };

        using StatusEffectsChangedEvent copy = StatusEffectsChangedEvent.Deserialize(sync.Serialize());

        Assert.Equal(new byte[] { 3, 255 }, copy.Levels.ToArray());
        Assert.Equal(new ushort[] { 1, 2 }, copy.EffectIds.ToArray());
        Assert.Equal(new ushort[] { 104, 101 }, copy.SourceIds.ToArray());
    }

    [Fact]
    public void CombatHitEvent_RoundTrip_KeepsTheStatusEffectLevel()
    {
        using CombatHitEvent hit = new() { AttackerNetworkId = 5UL, DefenderNetworkId = 6UL, Damage = 2.5f, RemainingHealth = 90f, StatusEffectId = 3, StatusEffectLevel = 2 };

        using CombatHitEvent copy = CombatHitEvent.Deserialize(hit.Serialize());

        Assert.Equal((ushort)3, copy.StatusEffectId);
        Assert.Equal((byte)2, copy.StatusEffectLevel);
        Assert.Equal(2.5f, copy.Damage);
    }

    [Fact]
    public void Version_IsAtLeastOneSinceStatusEffectLevels() => Assert.True(WireProtocol.Version >= 1, $"protocol {WireProtocol.Version} predates status effect levels");
}
