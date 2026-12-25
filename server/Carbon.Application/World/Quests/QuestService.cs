// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Actors;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Progression.Quests;
using Carbon.Simulation.World;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Carbon.Application.World.WorldChat;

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
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly OutboundTickBuffer _outbound;
    private readonly WorldTables _tables;
    private readonly CharacterPersistenceService _persistence;
    private readonly QuestRules _quests;
    private readonly IWorldClock _clock;
    private readonly BagLocks _bags;
    private readonly ICharacterChanges _characters;
    private readonly WorldChatService _notices;
    private readonly PowerAwardService _power;
    private readonly PlayerUpdateReplicator _updates;
    private readonly QuestJournal _journal;
    private readonly QuestAcceptance _acceptance;
    private readonly QuestStoredBest _storedBest;

    public QuestService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        OutboundTickBuffer outbound,
        WorldTables tables,
        CharacterPersistenceService persistence,
        QuestRules quests,
        QuestJournal journal,
        QuestAcceptance acceptance,
        QuestStoredBest storedBest,
        IWorldClock clock,
        BagLocks bags,
        ICharacterChanges characters,
        WorldChatService notices,
        PowerAwardService power,
        PlayerUpdateReplicator updates)
    {
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _actorsByNetworkId = actorsByNetworkId;
        _outbound = outbound;
        _tables = tables;
        _persistence = persistence;
        _quests = quests;
        _clock = clock;
        _bags = bags;
        _characters = characters;
        _notices = notices;
        _power = power;
        _updates = updates;
        _journal = journal;
        _acceptance = acceptance;
        _storedBest = storedBest;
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

            QuestVerdict verdict = QuestChainRules.MayAccept(_quests.Catalog, state.Quest);
            if (verdict != QuestVerdict.Allowed)
            {
                return verdict == QuestVerdict.ChainOver ? OpStatus.NotFound : OpStatus.Conflict;
            }

            _acceptance.AcceptLocked(state);
            return OpStatus.Ok;
        }
    }

    /// <summary>
    /// Turns the accepted quest in and pays its reward, all or nothing: with no room for the items or the gold nothing
    /// changes. A talk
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
            bool besideNpc = !QuestChainRules.IsOver(_quests.Catalog, index) &&
                this.IsBesideNpcLocked(state, npcNetworkId, (ushort)_quests.TargetOf(index));
            QuestVerdict verdict = QuestChainRules.MayTurnIn(_quests.Catalog, state.Quest, besideNpc);
            if (verdict != QuestVerdict.Allowed)
            {
                return verdict switch
                {
                    QuestVerdict.NotAccepted => OpStatus.NotFound,
                    QuestVerdict.NotBesideNpc => OpStatus.OutOfRange,
                    QuestVerdict.Allowed or QuestVerdict.ChainOver or QuestVerdict.AlreadyAccepted or QuestVerdict.NotSkippable or
                    QuestVerdict.GoalNotMet or _ => OpStatus.Conflict,
                };
            }

            QuestDefinition quest = _quests.Catalog[index];
            if (!WalletRoom.Fits(state, quest.Gold, 0L))
            {
                WalletRoom.Tell(_notices, state, quest.Gold, 0L);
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
                float durability = _tables.ItemRules.Items.TryGet(itemId, out Carbon.Items.Definitions.ItemArchetype? item) ? item.MaxDurability : 0f;
                ItemSlot reward = new(itemId, (ushort)quest.Items[i].Count, 0, durability);
                if (draft.Add(in reward, _tables.ItemRules.GetMaxStackSize(itemId)) != 0)
                {
                    return OpStatus.InventoryFull;
                }
            }

            // From here nothing can fail: the quest is closed first, so no hook below can see it open again.
            state.Quest = state.Quest.PassOn(_quests.Catalog);
            draft.CommitTo(state.Inventory);
            _mutationSlotScratch.Clear();
            InventorySlotRules.CollectModifiedSlots(before, state.Inventory.Slots, _mutationSlotScratch);
            _outbound.StageSlotChanges(connectionId, _mutationSlotScratch);
            if (quest.Gold > 0L)
            {
                _ = state.Wallet.TryCredit(CurrencyKind.Gold, quest.Gold, CurrencyReason.Quest, _clock.CurrentTick);
                _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(connectionId, state.Wallet.Gold, state.Wallet.Diamonds, state.Wallet.Sequence));
            }

            _power.Grant(state, (ulong)quest.Xp);
            _updates.StageStats(state, leveledUp: state.HasLeveledUpPending);
            _journal.TellCompleted(state, index);
            _journal.Tell(state);
            _characters.MarkDirty(state, inventoryChanged: true);
            return OpStatus.Ok;
        }
    }

    /// <summary>Passes over the current quest when it needs other players; nothing is paid (ADR-121 D3).</summary>
    public OpStatus TrySkipQuest(ulong connectionId)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead || state.IsCreative)
            {
                return OpStatus.Forbidden;
            }

            QuestVerdict verdict = QuestChainRules.MaySkip(_quests.Catalog, state.Quest);
            if (verdict != QuestVerdict.Allowed)
            {
                return verdict == QuestVerdict.ChainOver ? OpStatus.NotFound : OpStatus.Invalid;
            }

            _journal.Write(state, state.Quest.PassOn(_quests.Catalog));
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

            _journal.Write(state, state.Quest.Track(tracked));
            return OpStatus.Ok;
        }
    }

    /// <summary>The first quest of the chain is taken on entering the game (ADR-107 D2); every entry is told the state.</summary>
    public void EnterQuestLocked(PlayerState state)
    {
        this.PlaceByIdLocked(state);
        if (state.Quest is { Completed: 0, Accepted: false })
        {
            _acceptance.AcceptLocked(state);
        }
        else
        {
            _journal.Tell(state);
            _storedBest.ReadLocked(state);
        }
    }

    private void PlaceByIdLocked(PlayerState state)
    {
        CharacterQuest placed = state.Quest.FoundIn(_quests.Catalog);
        if (placed != state.Quest)
        {
            _journal.Keep(state, placed);
        }
    }

    private bool IsBesideNpcLocked(PlayerState state, ulong npcNetworkId, ushort archetypeId) =>
        _actorsByNetworkId.TryGetValue(npcNetworkId, out NpcActorProfile npc) &&
        npc.Kind == EntityKind.Npc && npc.ArchetypeId == archetypeId &&
        _simulation.TryGetEntityByNetworkId(npcNetworkId, out Carbon.Simulation.ECS.Entity entity) &&
        _simulation.Entities.HasTransform(entity) && _simulation.Entities.HasTransform(state.Entity) &&
        Vector2.DistanceSquared(
            _simulation.Entities.GetTransform(state.Entity).Position,
            _simulation.Entities.GetTransform(entity).Position) <= EconomyService.VendorRangeSq;
}
