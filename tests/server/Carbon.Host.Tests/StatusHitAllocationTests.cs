// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Simulation.ECS;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>A monster hit on the tick allocates nothing once the victim's buffer exists.</summary>
public sealed class StatusHitAllocationTests
{
    private const ushort FrostWolf = 103;

    [Fact]
    public void OnMonsterHit_InSteadyState_AllocatesNothing()
    {
        StatusRig rig = new(entropyLabel: 7UL);
        Hit(rig, 1UL, 200);

        long before = GC.GetAllocatedBytesForCurrentThread();
        Hit(rig, 201UL, 1000);

        (GC.GetAllocatedBytesForCurrentThread() - before).Should().Be(0L);
    }

    private static void Hit(StatusRig rig, ulong from, int count)
    {
        for (int i = 0; i < count; i++)
        {
            _ = rig.Hits.OnMonsterHit(
                rig.Player, 10UL, Entity.Null, 20UL, FrostWolf, dealt: 30f, victimMaxHealth: 100f, tick: from + (ulong)i,
                attackProcEffectKey: "poisoned", attackProcChance: 0.5f, rareProcEffectKey: "burning", rareProcChance: 0.25f);
        }
    }
}
