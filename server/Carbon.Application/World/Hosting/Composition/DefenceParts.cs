// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Defence;
using Carbon.Application.World.Duels;
using Carbon.Maps.Building.Defence;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes duels, raids, and what answers monsters' births, cries and attacks in one world.</summary>
internal sealed class DefenceParts
{
    public DefenceParts(WorldBlueprint built)
    {
        Duels.DuelTable duels = built.Character.DuelTable;
        Duels.DuelPairCheck duelPair = new(built.Character.Proximity, !built.Ground.Traits.IsTown && !built.Ground.Traits.IsArena,
            built.Character.BagLocks.TradesOrIsHeld, built.Character.Blocks);
        Duels.DuelRing ring = new(built.Ground.Simulation, built.Character.Proximity, built.Dependencies.TileSize);
        Duels.DuelHold hold = new(
            built.Ground.Simulation, built.Character.StatusEffects, new DuelReadying(built.Environment.Interruption, built.Hand.Unsaddling));
        Duels.DuelAnnouncer duelAnnouncer = new(built.Ground.Players, built.Ground.Outbound, built.Ground.Clock, built.Dependencies.TileSize, built.Dependencies.TickRate);
        Duels.DuelEnding ending = new(duels, hold, duelAnnouncer, built.Character.AchievementRecorder);
        Duels.DuelRequests duelRequests = new(duels, duelPair, ring, hold, ending, duelAnnouncer, built.Dependencies.TickRate);
        this.DuelRounds = new Duels.DuelRounds(duels, duelRequests, ring, ending, duelAnnouncer, built.Ground.Clock);
        this.Duels = new Duels.DuelService(built.Ground.Players, built.Ground.Clock, duels, duelRequests,
            ending, built.Ground.Invitations, duelAnnouncer)
        {
            Doors = built.Ground.ShutdownDoors,
        };
        DefenceRules raidRules = built.Dependencies.StructureCatalog.Rules.Defence;
        this.RaidDefenders = new(built.Ground.Players, built.Ground.Simulation, built.Settlement.Defence, built.Ground.BuildRights.Table, raidRules, built.Dependencies.TileSize);
        Defence.GuardPosts posts = new(built.Ground.ChunkWorld);
        Defence.RaidMarks raidMarks = new(built.Ground.ChunkWorld, built.Ground.DirtyChunks, built.Settlement.Defence, raidRules, built.Ground.Clock, built.Dependencies.TickRate);
        Defence.RaidStatus raidStatus = new(built.Ground.Outbound, built.Ground.Players, this.RaidDefenders, posts);
        Defence.OwedHorns owedHorns = new(raidMarks, built.Ground.Players, built.Character.BagLocks, built.Character.Changes, built.Ground.RewardDelivery, built.Ground.Tables, raidStatus);
        Defence.RaidWaves raidWaves = new(built.Ground.Simulation, built.Ground.ChunkWorld, built.Creature.Creatures, built.Creature.CreatureCatalog, built.Ground.Entropy, built.Ground.Clock, built.Dependencies.TileSize);
        RaidMonsters raidMonsters = new(built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Settlement.Defence);
        Defence.RaidSiege raidSiege = new(built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Ground.ChunkWorld, built.Building.Strikes, built.Settlement.Defence, built.Dependencies.TileSize);
        Defence.RaidRuins raidRuins = new(built.Settlement.Defence, built.Building.Restoration, built.Station.FurnaceRebuild, built.Field.Fields?.Built);
        Defence.RaidReward raidReward = new(built.Ground.Players, this.RaidDefenders, built.Character.PlayerDeeds,
            new DefenceRewardDrop(built.Ground.Entropy, built.Ground.Clock, built.Ground.Tables, built.Character.Throws),
            built.Dependencies.TileSize);
        Defence.RaidEnd raidEnd = new(raidMonsters, built.Settlement.Defence, raidRuins, raidMarks, raidStatus, raidReward);
        this.RaidRecovery = new Defence.RaidRecovery(built.Ground.ChunkWorld, built.Settlement.Defence, raidRuins, raidMarks, owedHorns);
        Defence.HornGround hornGround = new(
            built.Ground.Simulation, built.Ground.ChunkWorld, posts, built.Dependencies.StructureCatalog, built.Dependencies.WorldKind, built.Creature.CreatureContent.Spawning.VillageSafeMarginTiles, built.Dependencies.TileSize);
        Defence.PlotClaims plotClaims = new(built.Settlement.Defence, raidMarks, raidRules);
        Defence.RaidMuster raidMuster = new(built.Settlement.Defence, raidMarks, built.Character.Changes, this.RaidDefenders, built.Character.DerivedStats, raidWaves, raidStatus);
        this.WarHorn = new Defence.WarHorn(hornGround, plotClaims, built.Character.BagLocks, owedHorns, raidMuster, raidStatus)
        {
            Doors = built.Ground.ShutdownDoors,
        };
        Defence.RaidStep raidStep = new(raidMonsters, this.RaidDefenders, raidWaves, raidSiege, raidEnd, raidStatus, posts);
        this.RaidRound = new Defence.RaidRound(built.Settlement.Defence, posts, owedHorns, raidStep, built.Ground.Clock, built.Dependencies.TickRate);
        Monsters.SpawnedMonsterRules spawnedRules = new(
            built.Ground.Simulation, raidMonsters, built.Treasure.TreasureGuards, built.Environment.BossFight, built.Character.Chat, built.Ground.Traits.IsArena);
        Monsters.MonsterGear gear = new(built.Ground.Simulation, built.Ground.Entropy, built.Ground.Clock, built.Ground.Tables, built.Ground.Traits.IsArena);
        this.MonsterBirths = new Monsters.MonsterBirths(
            built.Ground.Simulation, built.Ground.ActorsByNetworkId, built.Creature.CreatureCatalog, built.Ground.Ids, spawnedRules, gear,
            new Monsters.MonsterWorth(built.Character.DerivedStats, built.Creature.Creatures));
        Monsters.MonsterSummons summons = new(
            built.Ground.Simulation, built.Creature.CreatureCatalog, spawnedRules,
            new Monsters.SummonPlaces(built.Ground.ChunkWorld, built.Dependencies.TileSize),
            new Monsters.SummonStats(built.Ground.Simulation, built.Creature.Creatures, built.Ground.ChunkWorld, built.Ground.Traits.IsArena),
            new Monsters.SummonedMonsters(built.Ground.Simulation, built.Creature.CreatureCatalog, built.Creature.Creatures, built.Ground.Entropy,
                built.Ground.Clock, built.Ground.Traits.IsArena, built.Dependencies.TileSize));
        this.MonsterCries = new Monsters.MonsterCries(
            built.Ground.Simulation, summons,
            new Monsters.MonsterRallies(built.Ground.Simulation, built.Creature.CreatureCatalog, built.Character.StatusEffects));
        this.AttackAnnouncements = new Monsters.AttackAnnouncements(built.Ground.Simulation, built.Ground.Area, built.Ground.Outbound);
    }

    internal Duels.DuelRounds DuelRounds { get; }

    internal Duels.DuelService Duels { get; }

    internal Monsters.MonsterBirths MonsterBirths { get; }

    internal Monsters.MonsterCries MonsterCries { get; }

    internal Monsters.AttackAnnouncements AttackAnnouncements { get; }

    internal Defence.RaidDefenders RaidDefenders { get; }

    internal RaidRecovery RaidRecovery { get; }

    internal RaidRound RaidRound { get; }

    internal WarHorn WarHorn { get; }
}
