// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Vitals;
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
            Effects = new StatusEffectWire[]
            {
                new() { EffectId = 1, Stacks = 2, RemainingMs = 8000U, DurationMs = 10_000U, Magnitude = 6f, SourceKind = 1, SourceId = 104, Level = 3 },
                new() { EffectId = 2, Stacks = 1, RemainingMs = 2500U, DurationMs = 3000U, Magnitude = 0.4f, SourceKind = 1, SourceId = 101, Level = 255 },
            },
        };

        using StatusEffectsChangedEvent copy = StatusEffectsChangedEvent.Deserialize(sync.Serialize());

        Assert.Equal(sync.Effects.ToArray(), copy.Effects.ToArray());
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
