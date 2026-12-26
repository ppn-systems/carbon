// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Codex;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Inventory;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Pairs;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.PlayerTrade;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Quests;
using Carbon.Application.World.Replication;
using Carbon.Application.World.StatusEffects;
using Carbon.Application.World.WorldChat;
using Carbon.Combat.Statuses;
using Carbon.Simulation.ECS;
using System.Collections.Generic;
using System;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes what a character carries and earns of one world.</summary>
internal sealed class CharacterParts
{
    public CharacterParts(WorldBlueprint built)
    {
        built.Ground.CodexMetadata.Rebuild(built.Creature.CreatureCatalog, built.Dependencies.Economy);
        CodexTransferCache codexCache = built.Ground.Shared.CodexCache;
        this.CodexSender = new CodexSender(built.Gate, built.Ground.OutboundSink, built.Ground.Outbound, built.Ground.CodexMetadata);
        this.AchievementRecorder = new Deeds.AchievementRecorder(built.Ground.Traits.IsRift, built.Ground.Shared.Achievements);
        this.Codex = new CodexDiscoveries(this.CodexSender, built.Ground.CodexMetadata, (state, deed, subject) => this.AchievementRecorder.OnAchievementDeedLocked(state, deed, subject));
        this.CodexLoader = new CodexLoader(built.Gate, built.Ground.Players, built.Dependencies.CodexStore, codexCache, this.Codex, this.CodexSender, built.Ground.Logger);
        this.CodexSaver = new CodexSaver(built.Gate, built.Ground.Players, built.Dependencies.CodexStore, codexCache, this.CodexLoader, built.Ground.Logger, built.Ground.Time);
        this.Needs = new NeedsService(
            built.Ground.Simulation,
            built.Ground.ChunkWorld.Buildings,
            built.Dependencies.TileSize,
            built.Ground.Tables,
            built.Dependencies.NeedsConfig,
            built.Dependencies.FoodCatalog,
            built.Ground.Entropy);
        StatusSaveCodec savedStatuses = new(() => built.Creature.LateStatuses.Value.Catalog, built.Dependencies.TickRate);
        this.StatusEffects = new StatusEffectService(built.Ground.Simulation, built.Dependencies.TickRate, built.Dependencies.StatusEffects, savedStatuses);
        built.Creature.LateStatuses.Set(this.StatusEffects);
        this.NeedsStatuses = new NeedsStatusEffects(built.Ground.Simulation, this.StatusEffects);
        this.MonsterHits = new MonsterHitStatuses(this.StatusEffects, built.Creature.CreatureCatalog, built.Ground.Entropy);
        this.Persistence = new CharacterPersistenceService(built.Ground.Simulation, this.Needs, this.StatusEffects, savedStatuses, built.Ground.Time, built.Ground.CharacterWrites);
        this.Owed = new Persistence.OwedCharacters(built.Dependencies.FarmPlots is null ? null : built.Ground.FarmBook, this.Persistence, built.Ground.Players, built.Ground.Flusher);
        this.LateSaves = new();
        this.Inventory = new InventoryService(
            built.Ground.Simulation,
            built.Ground.ChunkWorld.Buildings,
            built.Dependencies.TileSize,
            built.Ground.Entropy,
            built.Ground.Tables,
            built.Ground.Clock,
            built.Ground.NpcReach.HasCapableNpcNear,
            built.Creature.GroundLoot,
            built.Ground.Outbound,
            state => this.Changes!.MarkDirty(state, inventoryChanged: true),
            built.Dependencies.TickRate);
        this.Proximity = new(built.Ground.Simulation, built.Dependencies.TileSize, built.Dependencies.TickRate);
        this.Blocks = new(() => built.Ground.Shared.BlockList.OrNull);
        this.TradeTable = new PlayerTradeTable(built.Dependencies.TickRate);
        this.DuelTable = new Duels.DuelTable(built.Dependencies.TickRate);
        TradePairCheck tradePair = new(this.Proximity, this.Persistence, built.Ground.Players);
        PlayerTradeAnnouncer tradeAnnouncer = new(built.Ground.Players, built.Ground.Outbound, built.Ground.Clock, built.Dependencies.TickRate);
        PlayerTradeSwap swap = new(built.Ground.Tables, built.Ground.Outbound, state => this.TradeAftermath!.OnTradedLocked(state), built.Ground.Logger);
        this.PlayerTrade = new PlayerTradeService(built.Ground.Players, built.Ground.Clock, this.TradeTable, tradePair, new PlayerTradeRequestRule(this.TradeTable, this.DuelTable, this.Blocks, tradePair, built.Dependencies.TickRate),
            new PlayerTradeWindow(this.TradeTable, built.Ground.Players, built.Ground.Clock, tradePair, swap, tradeAnnouncer), built.Ground.Invitations, tradeAnnouncer);
        this.BagLocks = new BagLocks(built.Ground.Players, this.TradeTable, this.Persistence);
        this.Commerce = new EconomyService(built.Ground.Entropy, built.Dependencies.TickRate, built.Ground.Tables, built.Ground.Clock, built.Creature.GroundLoot, built.Ground.Outbound, built.Ground.ChunkWorld.NavGrid);
        this.ProgressionService = new CharacterProgressionService(built.Ground.Simulation, built.Dependencies.Progression, built.Creature.CreatureCatalog, built.Ground.Tables,
            built.Ground.Clock, state => this.Changes!.MarkDirty(state, inventoryChanged: false), this.Commerce.QueueWalletSync, built.Ground.Entropy);
        this.EnchantHooks = new EnchantStrikeHooks(built.Ground.Simulation, this.StatusEffects, built.Ground.Entropy, built.Ground.Clock, networkId => Monsters.ArchetypeMaps.OfActor(built.Ground.ActorsByNetworkId, networkId));
        this.ArchetypeByMonsterId = Monsters.ArchetypeMaps.ArchetypeById(built.Creature.CreatureCatalog);
        this.EnchantHooks.Configure(built.Ground.Tables.ItemRules, this.ArchetypeByMonsterId);
        this.LateDeaths = new();
        void Die(Entity monster) => this.LateDeaths.Value.Die(monster);
        this.Combat = new CombatService(built.Ground.Simulation, built.Ground.ChunkWorld, WorldLayers.Monster, built.Ground.Outbound, built.Ground.Area.CollectViewers,
            // The deaths are built further down, on top of combat.
            Die, built.Ground.Clock, this.EnchantHooks,
            (attacker, monster, damage, killed) => this.LateDeaths.Value.OnHurt(attacker, monster, damage, killed));
        this.StatsSnapshots = new PlayerStatsSnapshotBuilder(built.Ground.Simulation, this.ProgressionService, this.Needs, built.Ground.Clock, built.Dependencies.TickRate, built.Ground.Tables);
        this.Chat = new WorldChat.WorldChatService(built.Ground.Players, built.Ground.Simulation, built.Ground.Outbound, this.ProgressionService, built.Ground.Clock, this.BagLocks);
        this.Updates = new PlayerUpdateReplicator(built.Ground.Outbound, built.Ground.Area, this.StatsSnapshots, this.Chat, built.Ground.Tables);
        this.Power = new Progression.PowerAwardService(built.Ground.Simulation, this.ProgressionService, this.Updates);
        this.TowerBests = new Tower.TowerBests(built.Gate, built.Dependencies.TowerStore, built.Ground.Logger);
        // Only the rift world clears rifts, and it cannot without the progress it pays by.
        this.RiftLedger = built.Ground.Traits.IsRift || built.Dependencies.RiftStore is not null
            ? new Rift.RiftLedger(built.Dependencies.RiftStore ?? throw new ArgumentNullException(nameof(built), "A rift world needs a rift store."))
            : null;
        QuestRules quests = QuestRules.Compile(
            built.Dependencies.Quests, built.Creature.CreatureCatalog, built.Ground.Tables.ItemRules.ItemCatalog, built.Ground.Npcs);
        this.StoredBests = new Quests.StoredBests(this.TowerBests, this.RiftLedger, built.Ground.Logger);
        QuestJournal questJournal = new(built.Ground.Outbound, this.Persistence, this.Chat, quests);
        this.QuestGoals = new Quests.QuestGoals(quests, questJournal, this.ProgressionService, built.Ground.Traits.IsRift);
        // What is built above reads it only inside lambdas, so it waits for the goals it reads again.
        this.Changes = new Persistence.CharacterChanges(this.Persistence, this.Codex, this.QuestGoals);
        this.QuestBest = new Quests.QuestStoredBest(built.Gate, built.Ground.Players, quests, this.QuestGoals, this.StoredBests);
        QuestAcceptance questAcceptance = new(quests, questJournal, this.QuestGoals, new Quests.QuestHeadStart(built.Ground.ChunkWorld, built.Creature.Construction), this.QuestBest);
        this.QuestEntry = new Quests.QuestEntry(quests, questJournal, questAcceptance, this.QuestBest);
        QuestReward questReward = new(quests, built.Ground.Tables, built.Ground.Outbound, built.Ground.Clock, this.Power, this.Updates, this.Chat);
        QuestHandIn questHandIn = new(quests, questReward, questJournal, this.Changes, built.Ground.ActorsByNetworkId, built.Ground.Simulation);
        this.QuestRequests = new Quests.QuestRequests(built.Gate, built.Ground.Players, this.BagLocks, quests, questAcceptance, questHandIn, questJournal);

        this.PlayerDeeds = new Deeds.PlayerDeeds(this.AchievementRecorder, this.QuestGoals);
        this.TradeAftermath = new PlayerTrade.TradeAftermath(this.ProgressionService, this.Changes, this.Persistence, this.Updates, this.AchievementRecorder, built.Ground.Simulation);
        this.HarvestAftermath = new Props.HarvestAftermath(this.Persistence, this.AchievementRecorder, this.Power, this.Changes);
        this.BagExchanges = new Players.BagExchanges(this.Changes, this.Persistence);
    }

    internal AchievementRecorder AchievementRecorder { get; }

    internal Dictionary<string, ushort> ArchetypeByMonsterId { get; }

    internal Players.BagExchanges BagExchanges { get; }

    internal BagLocks BagLocks { get; }

    internal PlayerBlocks Blocks { get; }

    internal Persistence.CharacterChanges Changes { get; }

    internal WorldChatService Chat { get; }

    internal CodexDiscoveries Codex { get; }

    internal CodexLoader CodexLoader { get; }

    internal CodexSaver CodexSaver { get; }

    internal CodexSender CodexSender { get; }

    internal CombatService Combat { get; }

    internal EconomyService Commerce { get; }

    // Built here, not with the duels: a trade request asks it.
    internal Duels.DuelTable DuelTable { get; }

    internal EnchantStrikeHooks EnchantHooks { get; }

    internal Props.HarvestAftermath HarvestAftermath { get; }

    internal InventoryService Inventory { get; }

    internal Hosting.Late<Combat.MonsterDeathService> LateDeaths { get; }

    internal Hosting.Late<Persistence.WorldSaveService> LateSaves { get; }

    internal MonsterHitStatuses MonsterHits { get; }

    internal NeedsService Needs { get; }

    internal NeedsStatusEffects NeedsStatuses { get; }

    internal Persistence.OwedCharacters Owed { get; }

    internal CharacterPersistenceService Persistence { get; }

    internal Deeds.PlayerDeeds PlayerDeeds { get; }

    internal PlayerTradeService PlayerTrade { get; }

    internal Progression.PowerAwardService Power { get; }

    internal CharacterProgressionService ProgressionService { get; }

    internal PairProximity Proximity { get; }

    internal QuestStoredBest QuestBest { get; }

    internal QuestEntry QuestEntry { get; }

    internal QuestGoals QuestGoals { get; }

    internal QuestRequests QuestRequests { get; }

    internal Rift.RiftLedger? RiftLedger { get; }

    internal PlayerStatsSnapshotBuilder StatsSnapshots { get; }

    internal StatusEffectService StatusEffects { get; }

    internal Quests.StoredBests StoredBests { get; }

    internal Tower.TowerBests TowerBests { get; }

    internal PlayerTrade.TradeAftermath TradeAftermath { get; }

    internal PlayerTradeTable TradeTable { get; }

    internal PlayerUpdateReplicator Updates { get; }
}
