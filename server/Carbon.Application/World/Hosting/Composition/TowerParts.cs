// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Arenas;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Tower;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes the Tower Keeper's desk of a world and, in the tower world, the tower (ADR-095).</summary>
internal sealed class TowerParts
{
    public TowerParts(WorldBlueprint built, ArenaMonsters monsters, ArenaWayHome wayHome)
    {
        TowerLedger ledger = built.Ground.Shared.TowerLedger;
        ledger.Use(built.Ground.Tables.Tower, built.Ground.Entropy.BountyKey.Derive(GameplayDomain.Tower, 0UL));
        TowerKeeperReach reach = new(built.Ground.LivingPlayers, built.Ground.NpcReach, built.Ground.Tables);
        TowerPayout payout = new(built.Ground.Tables, built.Ground.RewardDelivery, built.Character.Changes, built.Character.BagLocks);
        this.Keeper = new TowerKeeperService(
            built.Gate, reach, payout, ledger, built.Character.BagLocks, built.Ground.Players, built.Ground.Outbound, built.Ground.Logger);
        if (!built.Ground.Traits.IsTower)
        {
            return;
        }

        WorldTicks ticks = new(built.Ground.Clock, built.Dependencies.TickRate);
        TowerRuns runs = new(built.Dependencies.TileSize);
        TowerWaves waves = new(
            monsters, built.Creature.CreatureCatalog, built.Creature.Creatures.Spawner.Scaling.Config.StatCurves, built.Defence.MonsterBirths,
            built.Ground.Entropy, ticks);
        TowerReports reports = new(built.Ground.Outbound, ticks);
        TowerClimbers climbers = new(built.Ground.Simulation, built.Character.StatusEffects);
        TowerRunEnds ends = new(runs, waves, reports, climbers, built.Ground.Players, wayHome);
        TowerFloorClears clears = new(ledger, wayHome, built.Character.PlayerDeeds, built.Ground.Players);
        TowerCensus census = new(runs, built.Ground.Players, built.Ground.ActorsByNetworkId, built.Ground.Simulation, wayHome);
        this.Tower = new TowerService(runs, census, new TowerRunStep(ends, waves, reports, clears, ticks), built.Ground.Tables);
        this.Admission = new TowerAdmission(built.Gate, runs, ends, built.Ground.Players, wayHome, built.Ground.Tables, ticks);
        this.Fates = new TowerFates(runs, ends, climbers);

        // The climbers are in this world, so a floor's pay is handed over on its tick.
        ledger.Paid = this.Keeper.DeliverAsync;
    }

    internal TowerKeeperService Keeper { get; }

    internal TowerService? Tower { get; }

    internal TowerAdmission? Admission { get; }

    internal TowerFates? Fates { get; }
}
