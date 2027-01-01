// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Abstractions.World.Snapshots.Player;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Runtime.Networking.Sinks.Combat;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-036 D4: the outbound sink copies each effect's level into the packets the client reads.</summary>
public sealed class StatusEffectLevelSinkTests
{
    [Fact]
    public void PopulateStatusEffectSync_Entries_CopiesTheLevelPerEntry()
    {
        using StatusEffectsChangedEvent pkt = new();
        StatusEffectEntry[] entries =
        [
            new(1, 2, 8000U, 10_000U, 6f, 1, 104, Level: 3),
            new(5, 1, 0U, 0U, 1f, 3, 0),
        ];

        StatusEffectSink.PopulateStatusEffectsChangedEvent(pkt, entries);

        pkt.Effects.ToArray().Select(static e => e.Level).Should().Equal([3, 1], "a derived effect is level I");
        pkt.Effects.ToArray().Select(static e => e.EffectId).Should().Equal([1, 5]);
        pkt.Effects.ToArray().Select(static e => e.SourceId).Should().Equal([104, 0]);
    }

    [Fact]
    public void PopulateCombatHit_RecycledPacket_TakesTheNewLevelEachTime()
    {
        using CombatHitEvent pkt = new();

        CombatEventSink.PopulateCombatHitEvent(pkt, new CombatHitSnapshot(1UL, 2UL, 2.5f, 90f, false, false, StatusEffectId: 3, StatusEffectLevel: 2));
        (pkt.StatusEffectId, pkt.StatusEffectLevel).Should().Be((3, 2));

        CombatEventSink.PopulateCombatHitEvent(pkt, new CombatHitSnapshot(1UL, 2UL, 5f, 85f, false, false));
        (pkt.StatusEffectId, pkt.StatusEffectLevel).Should().Be((0, 0), "a direct hit carries no level");
    }
}
