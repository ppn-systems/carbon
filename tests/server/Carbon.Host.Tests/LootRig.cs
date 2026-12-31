// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Combat.Kills;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Core;
using Carbon.Application.World.Death;
using Carbon.Application.World.Defence;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Replication;

namespace Carbon.Host.Tests;

/// <summary>
/// What a kill, a won defence and a death throw on the ground, without a world around them: only the rolls themselves
/// work, for the rest of <see cref="KillLoot"/> and <see cref="DeathGold"/> needs a world.
/// </summary>
internal sealed class LootRig
{
    public LootRig(
        GameplayEntropy entropy, IWorldClock clock, WorldTables tables, GroundLootService drops, BagReplicator replicator, ushort tickRate = 30)
    {
        ClaimedThrows throws = new(drops, tables, clock, tickRate);
        this.Kill = new(entropy, clock, tables, throws, derived: null!, bonus: null!, spoils: null!);
        this.Defence = new(entropy, clock, tables, throws);
        this.Death = new(holds: null!, derived: null!, entropy, clock, tables, throws, replicator);
    }

    public KillLoot Kill { get; }

    public DefenceRewardDrop Defence { get; }

    public DeathGold Death { get; }
}
