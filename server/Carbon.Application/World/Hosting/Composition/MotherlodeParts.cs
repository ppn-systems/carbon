// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Caverns;
using Carbon.Application.World.Props;
using Carbon.Maps.Caverns.Motherlodes;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes the motherlodes of one world (ADR-194 D7 to D10).</summary>
internal sealed class MotherlodeParts
{
    public MotherlodeParts(WorldBlueprint built, TilePresence presence, PropChangeNotice notice, PropHarvestReward reward)
    {
        this.Packs = new MotherlodePacks(
            built.Ground.Simulation, built.Ground.ChunkWorld, built.Creature.Creatures, presence, built.Ground.Clock, built.Dependencies.TickRate);
        this.Regrowth = new MotherlodeRegrowth(built.Ground.ChunkWorld, built.Ground.Tables, built.Ground.Time, presence, notice);
        this.Payout = new MotherlodePayout(
            built.Ground.Simulation, built.Ground.Tables, built.Ground.Entropy, built.Ground.Clock, built.Ground.RewardDelivery,
            built.Creature.GroundLoot, reward);
        this.Strikes = new MotherlodeStrikes(
            built.Ground.ChunkWorld, built.Ground.Players, new MotherlodeCrews(), this.Payout, this.Packs, this.Regrowth);
    }

    internal MotherlodePacks Packs { get; }

    internal MotherlodePayout Payout { get; }

    internal MotherlodeRegrowth Regrowth { get; }

    internal MotherlodeStrikes Strikes { get; }
}
