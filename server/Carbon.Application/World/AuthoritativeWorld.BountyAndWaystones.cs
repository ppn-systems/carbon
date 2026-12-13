// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.Bounties;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Construction;
using Carbon.Application.World.FastTravel;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Contracts.Items.C2S;
using Carbon.Contracts.Social;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World;

public sealed partial class AuthoritativeWorld : IWaystoneWorldEndpoint
{
    private BountyService? _bounties;
    private Action<ulong>? _onHomeRecallRequested;

    /// <inheritdoc/>
    string IWaystoneWorldEndpoint.Id => this.WorldId;

    /// <inheritdoc/>
    WorldKind IWaystoneWorldEndpoint.Kind => this.WorldKind;

    /// <summary>Gets the world spawn tile coordinate.</summary>
    public (int TileX, int TileY) SpawnTile => (
        (int)MathF.Floor(_chunkWorld.SpawnWorldPosition.X / this.TileSize),
        (int)MathF.Floor(_chunkWorld.SpawnWorldPosition.Y / this.TileSize));

    internal void SetBountyService(BountyService bounties) =>
        _bounties = bounties ?? throw new ArgumentNullException(nameof(bounties));

    internal Entropy.GameplayEntropy Entropy => _entropy;

    internal void SetHomeRecallCallback(Action<ulong> callback) =>
        _onHomeRecallRequested = callback ?? throw new ArgumentNullException(nameof(callback));

    /// <inheritdoc/>
    public bool TryFindOwnedBed(ulong ownerId, out int tileX, out int tileY)
    {
        lock (_gate)
        {
            Dictionary<(int X, int Y), StructureRecord>.Enumerator e = _chunkWorld.Construction.GetRecordsEnumerator();
            while (e.MoveNext())
            {
                KeyValuePair<(int X, int Y), StructureRecord> kvp = e.Current;
                if (kvp.Value.OwnerId == ownerId &&
                    kvp.Value.AnchorOffsetX == 0 &&
                    kvp.Value.AnchorOffsetY == 0 &&
                    _chunkWorld.Buildings.TryGetStructure(kvp.Key.X, kvp.Key.Y, out StructureTile st) &&
                    st.IsOccupied &&
                    !st.IsDestroyed &&
                    st.Type == StructureKind.WoodBed)
                {
                    tileX = kvp.Key.X;
                    tileY = kvp.Key.Y;
                    return true;
                }
            }
        }

        tileX = 0;
        tileY = 0;
        return false;
    }

    /// <inheritdoc/>
    public void CollectWaystones(ulong ownerId, List<(int TileX, int TileY)> results)
    {
        ArgumentNullException.ThrowIfNull(results);

        lock (_gate)
        {
            Dictionary<(int X, int Y), StructureRecord>.Enumerator e = _chunkWorld.Construction.GetRecordsEnumerator();
            while (e.MoveNext())
            {
                KeyValuePair<(int X, int Y), StructureRecord> kvp = e.Current;
                if (kvp.Value.OwnerId == ownerId &&
                    kvp.Value.AnchorOffsetX == 0 &&
                    kvp.Value.AnchorOffsetY == 0 &&
                    _chunkWorld.Buildings.TryGetStructure(kvp.Key.X, kvp.Key.Y, out StructureTile st) &&
                    st.IsOccupied &&
                    !st.IsDestroyed &&
                    st.Type == StructureKind.Waystone)
                {
                    results.Add(kvp.Key);
                }
            }
        }
    }

    /// <summary>Gets the structure owner id for the player bound to <paramref name="connectionId"/>.</summary>
    public bool TryGetOwnerId(ulong connectionId, out ulong ownerId)
    {
        lock (_gate)
        {
            if (_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                ownerId = ConstructionService.OwnerIdOf(state.SourceCharacter.Id);
                return true;
            }
        }

        ownerId = 0UL;
        return false;
    }

    /// <summary>
    /// Verifies that the player bound to <paramref name="connectionId"/> is within reach of an intact
    /// <paramref name="expectedKind"/> at or adjacent to (<paramref name="tileX"/>, <paramref name="tileY"/>).
    /// </summary>
    public bool IsNearStructureTile(ulong connectionId, int tileX, int tileY, StructureKind expectedKind, float maxRadiusTiles = 4.5f)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                return false;
            }

            Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
            float cx = (tileX + 0.5f) * this.TileSize;
            float cy = (tileY + 0.5f) * this.TileSize;
            float maxDist = maxRadiusTiles * this.TileSize;
            float dx = pos.X - cx;
            float dy = pos.Y - cy;
            float distSq = (dx * dx) + (dy * dy);
            float maxDistSq = maxDist * maxDist;
            if (distSq > maxDistSq)
            {
                return false;
            }

            for (int oy = -1; oy <= 1; oy++)
            {
                for (int ox = -1; ox <= 1; ox++)
                {
                    if (_chunkWorld.Buildings.TryGetStructure(tileX + ox, tileY + oy, out StructureTile st) &&
                        st.IsOccupied &&
                        !st.IsDestroyed &&
                        st.Type == expectedKind)
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    private bool IsCryptChestBossLocked(int tileX, int tileY)
    {
        float cx = (tileX + 0.5f) * this.TileSize;
        float cy = (tileY + 0.5f) * this.TileSize;
        float radius = 22f * this.TileSize;
        float radiusSq = radius * radius;

        foreach (KeyValuePair<ulong, NpcActorProfile> kvp in _actorsByNetworkId)
        {
            NpcActorProfile actor = kvp.Value;
            if (actor.Rank != MonsterRank.Boss ||
                !_simulation.TryGetEntityByNetworkId(kvp.Key, out Carbon.Simulation.ECS.Entity entity) ||
                !_simulation.Entities.IsAlive(entity) ||
                !_simulation.Entities.HasTransform(entity))
            {
                continue;
            }

            Vector2 pos = _simulation.Entities.GetTransform(entity).Position;
            float dx = pos.X - cx;
            float dy = pos.Y - cy;
            float distSq = (dx * dx) + (dy * dy);
            if (distSq <= radiusSq)
            {
                return true;
            }
        }

        return false;
    }

    private void SeedCavernChestLocked(int tileX, int tileY)
    {
        Span<StoredItemSlot> loot = stackalloc StoredItemSlot[6];
        int count = Caverns.CavernChestLootRoller.Roll(_entropy, _itemRules.ItemCatalog, tileX, tileY, _currentTick, loot);
        if (count > 0)
        {
            _chests.SeedLootIfEmptyLocked(tileX, tileY, loot[..count]);
        }
    }

    private bool TryInvokeSpecialConsumableLocked(PlayerState state, ItemArchetype archetype)
    {
        if (state.IsDead || _onHomeRecallRequested is null)
        {
            return false;
        }

        _onHomeRecallRequested(state.Session.ConnectionId);
        return true;
    }

    /// <inheritdoc/>
    public async ValueTask<(OpStatus Status, int DayNumber, BountyContractEntry[] Entries)> SubmitBountyActionAsync(
        ulong connectionId,
        BountyBoardAction action,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (_bounties is null)
        {
            return (OpStatus.NotFound, 0, []);
        }

        Guid characterId;
        int dayNumber;
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                return (OpStatus.NotFound, 0, []);
            }

            characterId = state.SourceCharacter.Id;
            dayNumber = Math.Max(1, _environment.ComputeDayNumber(_currentTick, this.TickRate));
        }

        if (action.Action is BountyActionKind.Accept or BountyActionKind.Claim &&
            !this.IsNearStructureTile(connectionId, action.TileX, action.TileY, StructureKind.BountyBoard))
        {
            BountyContractEntry[] current = await _bounties.QueryAsync(characterId, dayNumber, ct).ConfigureAwait(false);
            return (OpStatus.OutOfRange, dayNumber, current);
        }

        switch (action.Action)
        {
            case BountyActionKind.Query:
                {
                    BountyContractEntry[] entries = await _bounties.QueryAsync(characterId, dayNumber, ct).ConfigureAwait(false);
                    return (OpStatus.Ok, dayNumber, entries);
                }

            case BountyActionKind.Accept:
                {
                    (OpStatus status, BountyContractEntry[] entries) = await _bounties.AcceptAsync(characterId, dayNumber, action.SlotIndex, ct).ConfigureAwait(false);
                    if (status == OpStatus.Ok)
                    {
                        lock (_gate)
                        {
                            this.QueueSimpleNoticeLocked(connectionId, SystemNoticeKind.BountyAccepted, []);
                        }
                    }

                    return (status, dayNumber, entries);
                }

            case BountyActionKind.Abandon:
                {
                    (OpStatus status, BountyContractEntry[] entries) = await _bounties.AbandonAsync(characterId, dayNumber, action.SlotIndex, ct).ConfigureAwait(false);
                    return (status, dayNumber, entries);
                }

            case BountyActionKind.Claim:
                {
                    (OpStatus status, BountyContractEntry[] entries, _) = await _bounties.ClaimAsync(
                        characterId,
                        dayNumber,
                        action.SlotIndex,
                        tryConsumeItems: (itemId, qty) => this.TryConsumeBountyMaterial(connectionId, itemId, qty),
                        grantRewards: (gold, xp, itemId, itemCount) => this.GrantBountyRewards(connectionId, gold, xp, itemId, itemCount),
                        ct).ConfigureAwait(false);
                    return (status, dayNumber, entries);
                }

            case BountyActionKind.None:
            default:
                return (OpStatus.Invalid, dayNumber, []);
        }
    }

    private bool TryConsumeBountyMaterial(ulong connectionId, ushort itemId, ushort requiredQty)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) || requiredQty == 0)
            {
                return false;
            }

            int total = 0;
            InventoryContainer inv = state.Inventory;
            for (int i = 0; i < PlayerInventoryLayout.BagLimit && i < inv.Capacity; i++)
            {
                ItemSlot slot = inv.GetSlot(i);
                if (!slot.IsEmpty && slot.ItemId == itemId)
                {
                    total += slot.Quantity;
                }
            }

            if (total < requiredQty)
            {
                return false;
            }

            Span<ItemSlot> before = stackalloc ItemSlot[inv.Slots.Length];
            inv.Slots.CopyTo(before);

            int remaining = requiredQty;
            for (int i = 0; i < PlayerInventoryLayout.BagLimit && i < inv.Capacity && remaining > 0; i++)
            {
                ItemSlot slot = inv.GetSlot(i);
                if (slot.IsEmpty || slot.ItemId != itemId)
                {
                    continue;
                }

                int take = Math.Min(remaining, slot.Quantity);
                int left = slot.Quantity - take;
                inv.SetSlot(i, left > 0 ? slot with { Quantity = (ushort)left } : ItemSlot.Empty);
                remaining -= take;
            }

            this.StageBountySlotDiffsLocked(state, before);
            this.MarkCharacterDirtyLocked(state, inventoryChanged: true);
            return true;
        }
    }

    private void GrantBountyRewards(ulong connectionId, int gold, int xp, ushort rewardItemId, ushort rewardItemCount)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                return;
            }

            if (gold > 0)
            {
                _ = state.Wallet.TryCredit(CurrencyKind.Gold, gold, CurrencyReason.QuestReward, _currentTick);
                _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(
                    connectionId,
                    state.Wallet.Gold,
                    state.Wallet.Diamonds,
                    state.Wallet.Sequence));
            }

            if (xp > 0)
            {
                this.GrantExperienceLocked(state, (uint)xp, out _);
            }

            if (rewardItemId != 0 && rewardItemCount > 0 && _itemRules.Items.TryGet(rewardItemId, out ItemArchetype? itemDef))
            {
                InventoryContainer inv = state.Inventory;
                Span<ItemSlot> before = stackalloc ItemSlot[inv.Slots.Length];
                inv.Slots.CopyTo(before);

                ItemSlot reward = new(rewardItemId, rewardItemCount, 0, itemDef.MaxDurability);
                int leftover = inv.TryAdd(in reward, _itemRules.Items);
                this.StageBountySlotDiffsLocked(state, before);
                if (leftover > 0 && _simulation.Entities.HasTransform(state.Entity))
                {
                    Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
                    ItemSlot drop = reward with { Quantity = (ushort)leftover };
                    this.SpawnGroundLootLocked(pos, in drop);
                }
            }

            this.QueueSimpleNoticeLocked(
                connectionId,
                SystemNoticeKind.BountyClaimed,
                [gold.ToString(CultureInfo.InvariantCulture), xp.ToString(CultureInfo.InvariantCulture)]);
            this.MarkCharacterDirtyLocked(state, inventoryChanged: true);
        }
    }

    private void StageBountySlotDiffsLocked(PlayerState state, ReadOnlySpan<ItemSlot> before)
    {
        ReadOnlySpan<ItemSlot> after = state.Inventory.Slots;
        int len = Math.Min(before.Length, after.Length);
        for (int i = 0; i < len; i++)
        {
            if (after[i] != before[i])
            {
                _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, (ushort)i, after[i]));
            }
        }
    }

    private void QueueSimpleNoticeLocked(ulong connectionId, SystemNoticeKind kind, string[] args)
    {
        int offset = _outbound.Pending.Recipients.Count;
        _outbound.Pending.Recipients.Add(connectionId);
        _outbound.Pending.SystemNotices.Add(new OutboundSystemNotice(offset, 1, kind, args, _currentTick));
    }

    private void NotifyMonsterKilledForBountyLocked(PlayerState attacker, ushort archetypeId)
    {
        if (_bounties is null)
        {
            return;
        }

        ulong connectionId = attacker.Session.ConnectionId;
        Guid characterId = attacker.SourceCharacter.Id;
        int dayNumber = Math.Max(1, _environment.ComputeDayNumber(_currentTick, this.TickRate));
        BountyService service = _bounties;

        _ = Task.Run(async () =>
        {
            IReadOnlyList<byte> completed = await service.OnMonsterKilledAsync(characterId, dayNumber, archetypeId).ConfigureAwait(false);
            if (completed.Count > 0)
            {
                lock (_gate)
                {
                    if (_players.TryGetByConnection(connectionId, out _))
                    {
                        this.QueueSimpleNoticeLocked(connectionId, SystemNoticeKind.BountyReadyToClaim, []);
                    }
                }
            }
        });
    }
}
