// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Social;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Progression.Quests;
using Carbon.Simulation.World;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;

namespace Carbon.Application.World.Quests;

/// <summary>
/// The quest chain (ADR-107): progress comes from deeds reported where they succeed and from what the player already
/// has; accept, turn-in and tracking run on the tick.
/// </summary>
internal sealed class QuestService
{
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _mutationSlotScratch = new(8);
    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly ConstructionService _construction;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly OutboundTickBuffer _outbound;
    private readonly CharacterProgressionService _progression;
    private readonly Func<ItemRules> _itemRules;
    private readonly CharacterPersistenceService _persistence;
    private readonly QuestRules _quests;
    private readonly bool _isRiftWorld;
    private readonly IWorldClock _clock;
    private readonly IBagLocks _bags;
    private readonly ICharacterChanges _characters;
    private readonly ISystemNotices _notices;
    private readonly IPlayerGrowth _growth;

    public QuestService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        ConstructionService construction,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        OutboundTickBuffer outbound,
        CharacterProgressionService progression,
        Func<ItemRules> itemRules,
        CharacterPersistenceService persistence,
        QuestRules quests,
        bool isRiftWorld,
        IWorldClock clock,
        IBagLocks bags,
        ICharacterChanges characters,
        ISystemNotices notices,
        IPlayerGrowth growth)
    {
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _construction = construction;
        _actorsByNetworkId = actorsByNetworkId;
        _outbound = outbound;
        _progression = progression;
        _itemRules = itemRules;
        _persistence = persistence;
        _quests = quests;
        _isRiftWorld = isRiftWorld;
        _clock = clock;
        _bags = bags;
        _characters = characters;
        _notices = notices;
        _growth = growth;
    }

    /// <summary>Accepts the current quest; what the player already has counts at once.</summary>
    public OpStatus TryAcceptQuest(ulong connectionId)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead || state.IsCreative)
            {
                return OpStatus.Forbidden;
            }

            if (state.Quest.Completed >= _quests.Catalog.Count)
            {
                return OpStatus.NotFound;
            }

            if (state.Quest.Accepted)
            {
                return OpStatus.Conflict;
            }

            this.AcceptQuestLocked(state);
            return OpStatus.Ok;
        }
    }

    /// <summary>
    /// Turns the accepted quest in and pays its reward, all or nothing: with no room for the items nothing changes. A talk
    /// quest is turned in beside its NPC (<paramref name="npcNetworkId"/>).
    /// </summary>
    public OpStatus TryTurnInQuest(ulong connectionId, ulong npcNetworkId)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead || state.IsCreative ||
                _bags.IsBagLocked(connectionId))
            {
                return OpStatus.Forbidden;
            }

            int index = state.Quest.Completed;
            if (index >= _quests.Catalog.Count || !state.Quest.Accepted)
            {
                return OpStatus.NotFound;
            }

            QuestDefinition quest = _quests.Catalog[index];
            if (quest.Kind == QuestGoalKind.Talk)
            {
                if (!this.IsBesideNpcLocked(state, npcNetworkId, (ushort)_quests.TargetOf(index)))
                {
                    return OpStatus.OutOfRange;
                }
            }
            else if (state.Quest.Progress < quest.Count)
            {
                return OpStatus.Conflict;
            }

            Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
            state.Inventory.Slots.CopyTo(before);
            int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);
            Span<ItemSlot> draftBuffer = stackalloc ItemSlot[bagLimit];
            InventoryDraft draft = InventoryDraft.Begin(state.Inventory, draftBuffer, bagLimit);
            for (int i = 0; i < quest.Items.Count; i++)
            {
                uint itemId = _quests.RewardItemId(index, i);
                float durability = _itemRules().Items.TryGet(itemId, out Carbon.Items.Definitions.ItemArchetype? item) ? item.MaxDurability : 0f;
                ItemSlot reward = new(itemId, (ushort)quest.Items[i].Count, 0, durability);
                if (draft.Add(in reward, _itemRules().GetMaxStackSize(itemId)) != 0)
                {
                    return OpStatus.InventoryFull;
                }
            }

            // From here nothing can fail: the quest is closed first, so no hook below can see it open again.
            state.Quest = new CharacterQuest(index + 1, Accepted: false, Progress: 0L, state.Quest.Hidden);
            draft.CommitTo(state.Inventory);
            _mutationSlotScratch.Clear();
            InventorySlotRules.CollectModifiedSlots(before, state.Inventory.Slots, _mutationSlotScratch);
            this.StageMutationSlotsLocked(connectionId);
            if (quest.Gold > 0L && state.Wallet.TryCredit(CurrencyKind.Gold, quest.Gold, CurrencyReason.Quest, _clock.CurrentTick).IsOk)
            {
                _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(connectionId, state.Wallet.Gold, state.Wallet.Diamonds, state.Wallet.Sequence));
            }

            _growth.GrantPowerAndPotential(state, (ulong)quest.Xp);
            _growth.SyncStats(state, leveledUp: state.HasLeveledUpPending);
            _notices.Queue(connectionId, SystemNoticeKind.QuestCompleted, _quests.NoticeArgs(index));
            this.QueueQuestStatusLocked(state);
            _characters.MarkDirty(state, inventoryChanged: true);
            return OpStatus.Ok;
        }
    }

    /// <summary>Shows or hides the tracker line.</summary>
    public OpStatus TryTrackQuest(ulong connectionId, bool tracked)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                return OpStatus.Forbidden;
            }

            state.Quest = state.Quest with { Hidden = !tracked };
            this.QueueQuestStatusLocked(state);
            _persistence.MarkDirty(state, inventoryChanged: false);
            return OpStatus.Ok;
        }
    }

    /// <summary>The first quest of the chain is taken on entering the game (ADR-107 D2); every entry is told the state.</summary>
    public void EnterQuestLocked(PlayerState state)
    {
        if (state.Quest is { Completed: 0, Accepted: false })
        {
            this.AcceptQuestLocked(state);
        }
        else
        {
            this.QueueQuestStatusLocked(state);
        }
    }

    private void AcceptQuestLocked(PlayerState state)
    {
        state.Quest = state.Quest with { Accepted = true, Progress = 0L };
        this.QueueQuestStatusLocked(state);
        _persistence.MarkDirty(state, inventoryChanged: false);

        int index = state.Quest.Completed;
        QuestDefinition quest = _quests.Catalog[index];
        uint target = _quests.TargetOf(index);
        if (quest.Kind == QuestGoalKind.Build && this.HasBuiltLocked(state, (StructureKind)target))
        {
            this.AdvanceQuestLocked(state, quest.Count);
        }
        else if (quest.Kind == QuestGoalKind.Reach && this.HasReachedLocked(state, (BiomeKind)target))
        {
            this.AdvanceQuestLocked(state, quest.Count);
        }

        this.RefreshQuestLocked(state);
    }

    /// <summary>
    /// The single place a deed of a player is announced, under the world lock. It allocates nothing; another listener of
    /// the same deeds is added here.
    /// </summary>
    public void OnPlayerDeedLocked(PlayerState state, PlayerDeed deed, uint target, int count = 1)
    {
        int index = state.Quest.Completed;
        // ADR-106 D6: nothing done inside a rift counts.
        if (!state.Quest.Accepted || state.IsCreative || _isRiftWorld || index >= _quests.Catalog.Count)
        {
            return;
        }

        uint wanted = _quests.TargetOf(index);
        bool counts = _quests.Catalog[index].Kind switch
        {
            QuestGoalKind.Kill => deed == PlayerDeed.Kill && target == wanted,
            QuestGoalKind.Boss => deed == PlayerDeed.Kill && (wanted == 0U ? _quests.IsBoss(target) : target == wanted),
            QuestGoalKind.Craft => deed == PlayerDeed.Craft && target == wanted,
            QuestGoalKind.Build => deed == PlayerDeed.Build && target == wanted,
            QuestGoalKind.Reach => deed == PlayerDeed.Reach && target == wanted,
            QuestGoalKind.Sleep => deed == PlayerDeed.Sleep,
            QuestGoalKind.Fish => deed == PlayerDeed.Fish,
            QuestGoalKind.Enhance => deed == PlayerDeed.Enhance,
            QuestGoalKind.None or QuestGoalKind.Gather or QuestGoalKind.Talk or QuestGoalKind.Realm => false,
            _ => false,
        };
        if (counts)
        {
            this.AdvanceQuestLocked(state, state.Quest.Progress + count);
        }
    }

    /// <summary>Goals read from the character itself: the items it carries and its level.</summary>
    public void RefreshQuestLocked(PlayerState state)
    {
        int index = state.Quest.Completed;
        if (!state.Quest.Accepted || state.IsCreative || index >= _quests.Catalog.Count)
        {
            return;
        }

        QuestDefinition quest = _quests.Catalog[index];
        if (quest.Kind == QuestGoalKind.Realm)
        {
            this.AdvanceQuestLocked(state, _progression.Config.GetEquivalentStage(state.Power));
        }
        else if (quest.Kind == QuestGoalKind.Gather)
        {
            uint itemId = _quests.TargetOf(index);
            long held = 0L;
            ReadOnlySpan<ItemSlot> slots = state.Inventory.Slots;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i].ItemId == itemId)
                {
                    held += slots[i].Quantity;
                }
            }

            this.AdvanceQuestLocked(state, held);
        }
    }

    // Progress only ever rises, and stops at the quest's count.
    private void AdvanceQuestLocked(PlayerState state, long progress)
    {
        int index = state.Quest.Completed;
        int count = _quests.Catalog[index].Count;
        long next = Math.Min(progress, count);
        if (next <= state.Quest.Progress)
        {
            return;
        }

        state.Quest = state.Quest with { Progress = next };
        this.QueueQuestStatusLocked(state);
        _persistence.MarkDirty(state, inventoryChanged: false);
        if (next == count)
        {
            _notices.Queue(state.Session.ConnectionId, SystemNoticeKind.QuestReady, _quests.NoticeArgs(index));
        }
    }

    private void QueueQuestStatusLocked(PlayerState state) =>
        _outbound.Pending.QuestStatuses.Add(new OutboundQuestStatus(state.Session.ConnectionId, state.Quest));

    private bool IsBesideNpcLocked(PlayerState state, ulong npcNetworkId, ushort archetypeId) =>
        _actorsByNetworkId.TryGetValue(npcNetworkId, out NpcActorProfile npc) &&
        npc.Kind == EntityKind.Npc && npc.ArchetypeId == archetypeId &&
        _simulation.TryGetEntityByNetworkId(npcNetworkId, out Carbon.Simulation.ECS.Entity entity) &&
        _simulation.Entities.HasTransform(entity) && _simulation.Entities.HasTransform(state.Entity) &&
        Vector2.DistanceSquared(
            _simulation.Entities.GetTransform(state.Entity).Position,
            _simulation.Entities.GetTransform(entity).Position) <= EconomyService.VendorRangeSq;

    // A finished structure of the kind that this character owns, among the chunks in memory.
    private bool HasBuiltLocked(PlayerState state, StructureKind kind)
    {
        ulong owner = StructureOwners.OwnerIdOf(state.SourceCharacter.Id);
        foreach (KeyValuePair<(int X, int Y), StructureTile> placed in _chunkWorld.Buildings.PlacedStructures)
        {
            if (placed.Value.Type == kind && _construction.IsOwnedBy(placed.Key.X, placed.Key.Y, owner))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasReachedLocked(PlayerState state, BiomeKind biome) =>
        (byte)biome < 32 && ((state.Codex.DiscoveredBiomeMask & (1u << (byte)biome)) != 0U);


    private void StageMutationSlotsLocked(ulong connectionId)
    {
        for (int i = 0; i < _mutationSlotScratch.Count; i++)
        {
            (ushort idx, ItemSlot slot) = _mutationSlotScratch[i];
            _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(connectionId, idx, slot));
        }
    }
}
