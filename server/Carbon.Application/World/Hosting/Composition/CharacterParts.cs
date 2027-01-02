// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Combat.Damage;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Core.Persistence;
using Carbon.Application.World.Deeds;
using Carbon.Application.World.Inventory.Forge;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Pairs;
using Carbon.Application.World.Persistence.Characters;
using Carbon.Application.World.PlayerTrade;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Economy;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Quests;
using Carbon.Application.World.Replication;
using Carbon.Application.World.StatusEffects;
using Carbon.Application.World.Treasure;
using Carbon.Application.World.WorldChat;
using Carbon.Combat.Statuses;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Hosting.Composition;

/// <summary>Makes what a character carries and earns of one world.</summary>
internal sealed class CharacterParts
{
    public CharacterParts(WorldBlueprint built)
    {
        built.Ground.CodexMetadata.Rebuild(built.Creature.CreatureCatalog, built.Ground.Tables.Loot, built.Ground.Tables.Items);
        CodexTransferCache codexCache = built.Ground.Shared.CodexCache;
        this.CodexSender = new CodexSender(built.Gate, built.Ground.Sinks.Codex, built.Ground.Outbound, built.Ground.CodexMetadata);
        this.AchievementRecorder = new Deeds.AchievementRecorder(built.Ground.Traits.IsRift, built.Ground.Shared.Achievements);
        this.Codex = new CodexDiscoveries(this.CodexSender, built.Ground.CodexMetadata, (state, deed, subject) => this.AchievementRecorder.OnAchievementDeedLocked(state, deed, subject));
        this.CodexLoader = new CodexLoader(built.Gate, built.Ground.Players, built.Dependencies.CodexStore, codexCache, this.Codex, this.CodexSender, built.Ground.Logger);
        this.CodexSaver = new CodexSaver(built.Gate, built.Ground.Players, built.Dependencies.CodexStore, codexCache, this.CodexLoader, built.Ground.Logger);
        this.Needs = new NeedsService(
            built.Ground.Simulation,
            built.Ground.Tables,
            built.Dependencies.NeedsConfig,
            built.Dependencies.FoodCatalog,
            built.Ground.Entropy);
        StatusSaveCodec savedStatuses = new(() => built.Creature.LateStatuses.Value.Catalog, built.Dependencies.TickRate);
        this.StatusEffects = new StatusEffectService(built.Ground.Simulation, built.Dependencies.TickRate, built.Dependencies.StatusEffects, savedStatuses);
        built.Creature.LateStatuses.Set(this.StatusEffects);
        this.NeedsStatuses = new NeedsStatusEffects(built.Ground.Simulation, this.StatusEffects);
        this.MonsterHits = new MonsterHitStatuses(this.StatusEffects, built.Creature.CreatureCatalog, built.Ground.Entropy);
        this.SaveHolds = new CharacterSaveHolds(built.Ground.CharacterWrites);
        this.Exchanges = new CharacterExchanges();
        this.Records = new CharacterRecords(built.Ground.Simulation, this.Needs, this.StatusEffects, savedStatuses, built.Ground.Time, built.Ground.CharacterWrites);
        this.SaveQueue = new CharacterSaveQueue(this.Records, this.SaveHolds, this.Exchanges, built.Ground.Simulation, built.Ground.CharacterWrites, built.Ground.Time);
        this.RiftLedger = new Rift.Rewards.RiftLedger(built.Dependencies.RiftStore);
        this.TreasureLedger = new TreasureHuntLedger(built.Gate, built.Dependencies.TreasureStore);
        this.Earnings = new Persistence.Handover.UnstoredEarnings(this.TreasureLedger, this.RiftLedger);
        this.Owed = new Persistence.Handover.OwedCharacters(
            built.Dependencies.FarmPlots is null ? null : built.Ground.FarmBook, this.SaveHolds, this.SaveQueue, built.Ground.Players, built.Ground.Flusher,
            this.Earnings);
        this.LateSaves = new();
        this.Venues = new CraftingVenueQuery(built.Ground.ChunkWorld, built.Dependencies.TileSize, built.Ground.NpcReach.HasCapableNpcNear);
        this.Proximity = new(built.Ground.Simulation, built.Dependencies.TileSize, built.Dependencies.TickRate);
        this.Blocks = new(() => built.Ground.Shared.BlockList.OrNull);
        this.TradeTable = new PlayerTradeTable(built.Dependencies.TickRate);
        this.DuelTable = new Duels.DuelTable(built.Dependencies.TickRate);
        TradePairCheck tradePair = new(this.Proximity, this.SaveHolds, built.Ground.Players);
        this.BagLocks = new BagLocks(built.Ground.Players, this.TradeTable, this.SaveHolds);
        this.Throws = new ClaimedThrows(built.Creature.GroundLoot, built.Ground.Tables, built.Ground.Clock, built.Dependencies.TickRate);
        this.DerivedStats = new DerivedStats(built.Ground.Simulation, built.Dependencies.Progression, built.Ground.Tables);
        void MarkProgressDirty(PlayerState state) => this.Changes!.MarkDirty(state, inventoryChanged: false);
        this.AttributeAllocation = new AttributeAllocation(built.Ground.Simulation, this.DerivedStats, MarkProgressDirty);
        this.SkillTraining = new SkillTrainingService(
            this.DerivedStats, built.Ground.Tables, built.Ground.Clock, MarkProgressDirty, built.Ground.BagReplicator.StageWallet, this.AttributeAllocation);
        this.TrainingTrim = new KillTrainingTrim(this.DerivedStats, this.SkillTraining, built.Ground.Time, built.Dependencies.SingleplayerMode);
        this.SkillBar = new SkillBar(built.Ground.Tables, MarkProgressDirty);
        this.IncomingDamage = new IncomingDamage(
            built.Ground.Simulation, this.DerivedStats, built.Creature.CreatureCatalog, built.Ground.Clock, built.Ground.Entropy);
        this.EnchantHooks = new EnchantStrikeHooks(built.Ground.Simulation, this.StatusEffects, built.Ground.Entropy, built.Ground.Clock, networkId => Monsters.ArchetypeMaps.OfActor(built.Ground.ActorsByNetworkId, networkId));
        this.ArchetypeByMonsterId = Monsters.ArchetypeMaps.ArchetypeById(built.Creature.CreatureCatalog);
        this.EnchantHooks.Configure(built.Ground.Tables.ItemRules, this.ArchetypeByMonsterId);
        this.LateDeaths = new();
        void Die(Entity monster) => this.LateDeaths.Value.Die(monster);
        this.CombatAnnouncer = new CombatAnnouncer(built.Ground.Outbound, built.Ground.Area.CollectViewers);
        this.MonsterDamage = new MonsterDamage(built.Ground.Simulation, built.Ground.ChunkWorld.Physics, this.CombatAnnouncer,
            // The deaths are built further down, on top of combat.
            Die, built.Ground.Clock, this.EnchantHooks,
            (attacker, monster, damage, killed) => this.LateDeaths.Value.OnHurt(attacker, monster, damage, killed));
        PlayerStatsSnapshotBuilder statsSnapshots = new(built.Ground.Simulation, this.Needs, built.Ground.Cooldowns, built.Dependencies.TickRate, built.Ground.Tables);
        this.Chat = new WorldChat.WorldChatService(built.Ground.Players, built.Ground.Simulation, built.Ground.Outbound, built.Ground.BagReplicator, this.DerivedStats, built.Ground.Clock, this.BagLocks);
        this.Updates = new PlayerUpdateReplicator(built.Ground.Outbound, built.Ground.Area, statsSnapshots, this.Chat.QueueLevelUpNoticeLocked, built.Ground.Tables);
        this.Power = new Progression.PowerAwardService(
            built.Ground.Simulation, this.DerivedStats, this.Updates, built.Dependencies.Rules.PowerRate);
        QuestRules quests = QuestRules.Compile(
            built.Dependencies.Quests, built.Creature.CreatureCatalog, built.Ground.Tables.ItemRules.ItemCatalog, built.Ground.Npcs);
        this.StoredBests = new Quests.StoredBests(built.Ground.Shared.TowerLedger, this.RiftLedger, built.Ground.Logger);
        QuestJournal questJournal = new(built.Ground.Outbound, this.Chat, quests);
        this.QuestGoals = new Quests.QuestGoals(quests, questJournal, built.Ground.Traits.IsRift);
        // What is built above reads it only inside lambdas, so it waits for the goals it reads again.
        this.Changes = new Persistence.Characters.CharacterChanges(this.Exchanges, this.Codex, this.QuestGoals);
        this.QuestBest = new Quests.QuestStoredBest(built.Gate, built.Ground.Players, quests, this.QuestGoals, this.StoredBests);
        QuestAcceptance questAcceptance = new(quests, questJournal, this.QuestGoals, new Quests.QuestHeadStart(built.Ground.ChunkWorld, built.Ground.ChunkWorld.Records), this.QuestBest);
        this.QuestEntry = new Quests.QuestEntry(quests, questJournal, questAcceptance, this.QuestBest);
        QuestReward questReward = new(quests, built.Ground.Tables, built.Ground.RewardDelivery, this.Power, this.Updates, this.Chat);
        QuestHandIn questHandIn = new(quests, questReward, questJournal, this.Changes, built.Ground.NpcReach, this.AchievementRecorder);
        this.QuestChoices = new Quests.QuestChoices(built.Gate, built.Ground.Players, this.BagLocks, quests, questAcceptance, questHandIn, questJournal);
        this.QuestRequests = new Quests.QuestRequests(this.QuestChoices, built.Ground.Commands);

        this.PlayerDeeds = new Deeds.PlayerDeeds(this.AchievementRecorder, this.QuestGoals);
        PlayerTrade.TradeAftermath tradeAftermath = new(this.DerivedStats, this.Changes, this.Exchanges, this.Updates, this.AchievementRecorder, built.Ground.Simulation);
        PlayerTradeAnnouncer tradeAnnouncer = new(built.Ground.Players, built.Ground.Outbound, built.Ground.Clock, built.Dependencies.TickRate);
        PlayerTradeSwap swap = new(built.Ground.Tables, built.Ground.BagReplicator, tradeAftermath.OnTradedLocked, built.Ground.Logger);
        PlayerTradeRequestRule tradeRequests = new(this.TradeTable, this.DuelTable, this.Blocks, tradePair, built.Dependencies.TickRate);
        this.PlayerTrade = new PlayerTradeService(built.Ground.Players, built.Ground.Clock, this.TradeTable, tradeRequests,
            new PlayerTradeWindow(this.TradeTable, built.Ground.Players, built.Ground.Clock, tradePair, swap, tradeAnnouncer), built.Ground.Invitations, tradeAnnouncer);
        this.TradeWatch = new PlayerTradeWatch(this.PlayerTrade, this.TradeTable, tradePair, tradeRequests, built.Ground.Clock);
        this.HarvestAftermath = new Props.HarvestAftermath(this.Exchanges, this.AchievementRecorder, this.Power, this.Changes);
        this.BagExchanges = new Players.Economy.BagExchanges(this.Changes, this.Exchanges);
    }

    internal AchievementRecorder AchievementRecorder { get; }

    internal Dictionary<string, ushort> ArchetypeByMonsterId { get; }

    internal Players.Economy.BagExchanges BagExchanges { get; }

    internal BagLocks BagLocks { get; }

    internal PlayerBlocks Blocks { get; }

    internal Persistence.Characters.CharacterChanges Changes { get; }

    internal WorldChatService Chat { get; }

    internal CodexDiscoveries Codex { get; }

    internal CodexLoader CodexLoader { get; }

    internal CodexSaver CodexSaver { get; }

    internal CodexSender CodexSender { get; }

    internal CombatAnnouncer CombatAnnouncer { get; }

    internal MonsterDamage MonsterDamage { get; }

    internal ClaimedThrows Throws { get; }

    // Built here, not with the duels: a trade request asks it.
    internal Duels.DuelTable DuelTable { get; }

    internal EnchantStrikeHooks EnchantHooks { get; }

    internal Props.HarvestAftermath HarvestAftermath { get; }

    internal CraftingVenueQuery Venues { get; }

    internal Core.Late<Combat.Kills.MonsterDeath> LateDeaths { get; }

    internal Core.Late<SaveSoon> LateSaves { get; }

    internal MonsterHitStatuses MonsterHits { get; }

    internal NeedsService Needs { get; }

    internal NeedsStatusEffects NeedsStatuses { get; }

    internal Persistence.Handover.OwedCharacters Owed { get; }

    internal CharacterExchanges Exchanges { get; }

    internal CharacterRecords Records { get; }

    internal CharacterSaveHolds SaveHolds { get; }

    internal CharacterSaveQueue SaveQueue { get; }

    internal Deeds.PlayerDeeds PlayerDeeds { get; }

    internal PlayerTradeService PlayerTrade { get; }

    internal Progression.PowerAwardService Power { get; }

    internal AttributeAllocation AttributeAllocation { get; }

    internal DerivedStats DerivedStats { get; }

    internal IncomingDamage IncomingDamage { get; }

    internal SkillBar SkillBar { get; }

    internal SkillTrainingService SkillTraining { get; }

    internal KillTrainingTrim TrainingTrim { get; }

    internal PairProximity Proximity { get; }

    internal QuestStoredBest QuestBest { get; }

    internal QuestEntry QuestEntry { get; }

    internal QuestGoals QuestGoals { get; }

    internal Quests.QuestChoices QuestChoices { get; }

    internal QuestRequests QuestRequests { get; }

    internal Rift.Rewards.RiftLedger RiftLedger { get; }

    internal Persistence.Handover.UnstoredEarnings Earnings { get; }

    internal TreasureHuntLedger TreasureLedger { get; }

    internal StatusEffectService StatusEffects { get; }

    internal Quests.StoredBests StoredBests { get; }

    internal PlayerTradeTable TradeTable { get; }

    internal PlayerTradeWatch TradeWatch { get; }

    internal PlayerUpdateReplicator Updates { get; }
}
