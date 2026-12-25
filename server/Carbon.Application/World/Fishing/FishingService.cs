// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Quests;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Economy;
using Carbon.Economy.Fishing;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;
using Carbon.Simulation.World;
using Carbon.Application.World.Actions;

namespace Carbon.Application.World.Fishing;

/// <summary>Fishing (ADR-083): cast, wait, bite, reel. The server rolls the wait and the fish with the secret key.</summary>
internal sealed class FishingService
{
    /// <summary>World units a fisher may be nudged before it counts as moving.</summary>
    private const float FishingDriftTolerance = 2f;

    private ulong _fishingNonce;

    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly WorldEnvironmentState _environment;
    private readonly WorldTables _tables;
    private readonly GameplayEntropy _entropy;
    private readonly OutboundTickBuffer _outbound;
    private readonly GroundLootService _groundLoot;
    private readonly WorldCodexCoordinator _codex;
    private readonly CombatService _combat;
    private readonly float _tileSize;
    private readonly ushort _tickRate;
    private readonly float _rainWaitMultiplier;
    private readonly IRain _rain;
    private readonly IWorldClock _clock;
    private readonly ICharacterChanges _characters;
    private readonly IBagLocks _bags;
    private readonly IPlayerDeeds _deeds;
    private readonly EquipmentWearService _toolWear;
    private readonly IFishedMaps _fishedMaps;
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _changedSlots = new(8);

    public FishingService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        WorldEnvironmentState environment,
        WorldTables tables,
        GameplayEntropy entropy,
        OutboundTickBuffer outbound,
        GroundLootService groundLoot,
        WorldCodexCoordinator codex,
        CombatService combat,
        float tileSize,
        ushort tickRate,
        float rainWaitMultiplier,
        IRain rain,
        IWorldClock clock,
        ICharacterChanges characters,
        IBagLocks bags,
        IPlayerDeeds deeds,
        EquipmentWearService toolWear,
        IFishedMaps fishedMaps)
    {
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _environment = environment;
        _tables = tables;
        _entropy = entropy;
        _outbound = outbound;
        _groundLoot = groundLoot;
        _codex = codex;
        _combat = combat;
        _tileSize = tileSize;
        _tickRate = tickRate;
        _rainWaitMultiplier = rainWaitMultiplier;
        _rain = rain;
        _clock = clock;
        _characters = characters;
        _bags = bags;
        _deeds = deeds;
        _toolWear = toolWear;
        _fishedMaps = fishedMaps;
    }

    /// <summary>
    /// Casts the held rod at a water tile. Synchronous form used by the tick and tests; handlers queue
    /// it for the tick. A refused cast changes nothing, and a running cast is never replaced.
    /// </summary>
    public OpStatus TryFishingCast(ulong connectionId, int tileX, int tileY)
    {
        lock (_gate)
        {
            FishingTable? table = _tables.Economy?.Fishing;
            if (table is null ||
                !_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead || _bags.IsBagLocked(connectionId) ||
                !_simulation.Entities.HasTransform(state.Entity) || !_simulation.Entities.HasHealth(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            if (state.Fishing.IsActive)
            {
                return OpStatus.Conflict;
            }

            byte slotIndex = state.Session.SelectedHotbarSlot;
            ItemSlot held = state.Inventory.GetSlot(slotIndex);
            if (held.IsEmpty || !table.TryGetRod(held.ItemId, out FishingRod rod))
            {
                return OpStatus.Forbidden;
            }

            Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
            Vector2 target = new((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize);
            float reach = table.CastRangeTiles * _tileSize;
            if (Vector2.DistanceSquared(position, target) > reach * reach)
            {
                return OpStatus.OutOfRange;
            }

            if (this.TierAt(tileX, tileY) == WaterDepthTier.Dry)
            {
                return OpStatus.Invalid;
            }

            if (!this.HasCastSightLocked(position, target))
            {
                return OpStatus.OutOfRange;
            }

            DeterministicRandom random = CreateFishingRandom(_entropy.KeyAt(_clock.CurrentTick), _clock.CurrentTick, state.Session.PlayerNetworkId, ++_fishingNonce);
            float waitSeconds = FishingTable.RollWaitSeconds(in rod, ref random);
            int standX = (int)MathF.Floor(position.X / _tileSize);
            int standY = (int)MathF.Floor(position.Y / _tileSize);
            if (_rain.IsRaining && !_chunkWorld.Buildings.IsRoofedAt(standX, standY))
            {
                waitSeconds *= _rainWaitMultiplier; // ADR-091 D3.
            }

            state.Fishing = new FishingLine
            {
                Phase = FishingPhase.Waiting,
                TileX = tileX,
                TileY = tileY,
                BiteTick = _clock.CurrentTick + (ulong)MathF.Ceiling(waitSeconds * _tickRate),
                RodItemId = held.ItemId,
                Slot = slotIndex,
                Origin = position,
                Health = _simulation.Entities.GetHealth(state.Entity).Current,
                Biome = _chunkWorld.GetTileAtWorld(standX, standY).Biome,
            };
            this.QueueFishingStatusLocked(connectionId, FishingPhase.Waiting, tileX, tileY, 0U);
            return OpStatus.Ok;
        }
    }

    /// <summary>
    /// Reels in the running cast: a fish after the bite and inside the window, nothing before it. Synchronous form used by
    /// the tick and tests; handlers queue it for the tick.
    /// </summary>
    public OpStatus TryFishingReel(ulong connectionId)
    {
        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead)
            {
                return OpStatus.Forbidden;
            }

            if (!state.Fishing.IsActive)
            {
                return OpStatus.NotFound;
            }

            // A cancel cause that arrived since the last tick (a trade, a moved rod) still wins over the reel.
            if (this.IsCastBrokenLocked(state))
            {
                this.EndLocked(state, FishingPhase.Cancelled);
                return OpStatus.NotFound;
            }

            if (state.Fishing.Phase != FishingPhase.Bite || _clock.CurrentTick - state.Fishing.BiteTick > this.FishingWindowTicksLocked())
            {
                this.EndLocked(state, FishingPhase.Missed);
                return OpStatus.Ok;
            }

            this.LandFishLocked(state);
            return OpStatus.Ok;
        }
    }

    /// <summary>Breaks casts, signals bites and expires windows. Runs once per tick; allocates nothing.</summary>
    public void StepLocked()
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in _players)
        {
            PlayerState state = pair.Value;
            if (!state.Fishing.IsActive)
            {
                continue;
            }

            if (this.IsCastBrokenLocked(state))
            {
                this.EndLocked(state, FishingPhase.Cancelled);
                continue;
            }

            ref FishingLine line = ref state.Fishing;
            line.Health = _simulation.Entities.GetHealth(state.Entity).Current;
            if (line.Phase == FishingPhase.Waiting && _clock.CurrentTick >= line.BiteTick)
            {
                line.Phase = FishingPhase.Bite;
                line.BiteTick = _clock.CurrentTick;
                this.QueueFishingStatusLocked(pair.Key, FishingPhase.Bite, line.TileX, line.TileY, 0U);
            }
            else if (line.Phase == FishingPhase.Bite && _clock.CurrentTick - line.BiteTick >= this.FishingWindowTicksLocked())
            {
                this.EndLocked(state, FishingPhase.Missed);
            }
        }
    }

    // ADR-083 D1: moving, changing the held item, being hit, dying, trading or a duel (ADR-084) breaks the cast. Leaving the world drops the
    // whole player state, so it needs no check here.
    private bool IsCastBrokenLocked(PlayerState state)
    {
        ref FishingLine line = ref state.Fishing;
        if (state.IsDead || _tables.Economy?.Fishing is null || _bags.IsBagLocked(state.Session.ConnectionId) ||
            !_simulation.Entities.HasTransform(state.Entity) || !_simulation.Entities.HasHealth(state.Entity) ||
            state.Session.SelectedHotbarSlot != line.Slot)
        {
            return true;
        }

        ItemSlot held = state.Inventory.GetSlot(line.Slot);
        return held.ItemId != line.RodItemId ||
            _simulation.Entities.GetHealth(state.Entity).Current < line.Health ||
            Vector2.DistanceSquared(_simulation.Entities.GetTransform(state.Entity).Position, line.Origin) >
                FishingDriftTolerance * FishingDriftTolerance;
    }

    /// <inheritdoc/>
    public void CancelCast(PlayerState state) => this.EndLocked(state, FishingPhase.Cancelled);

    /// <summary>Ends a cast that something broke. Call under the world lock.</summary>
    public void CancelCastLocked(PlayerState state) => this.EndLocked(state, FishingPhase.Cancelled);

    public void EndLocked(PlayerState state, FishingPhase result)
    {
        if (!state.Fishing.IsActive)
        {
            return;
        }

        int tileX = state.Fishing.TileX;
        int tileY = state.Fishing.TileY;
        state.Fishing = default;
        this.QueueFishingStatusLocked(state.Session.ConnectionId, result, tileX, tileY, 0U);
    }

    private void LandFishLocked(PlayerState state)
    {
        GameEconomy economy = _tables.Economy!;
        FishingTable table = economy.Fishing!;
        FishingLine line = state.Fishing;
        _ = table.TryGetRod(line.RodItemId, out FishingRod rod);
        DeterministicRandom random = CreateFishingRandom(_entropy.KeyAt(_clock.CurrentTick), _clock.CurrentTick, state.Session.PlayerNetworkId, ++_fishingNonce);
        int hour = (int)_environment.ComputeTimeOfDayHours(_clock.CurrentTick, _tickRate) % 24;
        uint fishId = table.RollFish(this.TierAt(line.TileX, line.TileY), hour, line.Biome, rod.Rank, ref random);
        if (fishId == 0U)
        {
            // The water changed under the float (a bridge, a filled tile).
            this.EndLocked(state, FishingPhase.Cancelled);
            return;
        }

        state.Fishing = default;
        ulong connectionId = state.Session.ConnectionId;
        Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
        state.Inventory.Slots.CopyTo(before);

        ItemSlot fish = new(fishId, 1);
        int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);
        Span<ItemSlot> draftBuffer = stackalloc ItemSlot[bagLimit];
        InventoryDraft draft = InventoryDraft.Begin(state.Inventory, draftBuffer, bagLimit);
        if (draft.Add(in fish, _tables.ItemRules.GetMaxStackSize(fishId)) == 0)
        {
            draft.CommitTo(state.Inventory);
            _codex.RecordItemDiscoveredLocked(state, fishId);
        }
        else
        {
            // ADR-083 D7: a full bag drops the fish at the fisher's feet, reserved like kill loot.
            LootClaim claim = LootClaim.FromRules(
                economy.Config.GroundLoot,
                state.SourceCharacter.Id,
                state.Session.PlayerNetworkId,
                _clock.CurrentTick,
                _tickRate);
            _groundLoot.SpawnClaimed(line.Origin, in fish, in claim);
        }

        _deeds.RecordDeed(state, AchievementDeed.FishCaught, fishId);
        _deeds.RecordQuestDeed(state, PlayerDeed.Fish, fishId);
        _fishedMaps.TryFishUpMap(state, line.Origin);

        ItemSlot held = state.Inventory.GetSlot(line.Slot);
        if (!state.IsCreative)
        {
            _ = _toolWear.WearActiveTool(state, in held, 1f, out _);
        }

        _changedSlots.Clear();
        InventorySlotRules.CollectModifiedSlots(before, state.Inventory.Slots, _changedSlots);
        _outbound.StageSlotChanges(connectionId, _changedSlots);
        _characters.MarkDirty(state, inventoryChanged: _changedSlots.Count > 0);
        this.QueueFishingStatusLocked(connectionId, FishingPhase.Caught, line.TileX, line.TileY, fishId);
    }

    private ulong FishingWindowTicksLocked() => (ulong)MathF.Round((_tables.Economy?.Fishing?.ReelWindowSeconds ?? 0f) * _tickRate);

    private static DeterministicRandom CreateFishingRandom(GameplayKey key, ulong tick, ulong ownerId, ulong nonce) =>
        key.CreateRandom(GameplayDomain.Fishing, tick, ownerId, nonce);

    public WaterDepthTier TierAt(int tileX, int tileY) => _chunkWorld.GetWaterTierAt(new Vector2((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize));

    // Walls, cliffs and trees between the fisher and the water's edge block a cast, with the one line-of-sight rule combat
    // uses. Past the edge only a building or solid land does: deep water blocks movement, not a thrown line.
    private bool HasCastSightLocked(Vector2 from, Vector2 to)
    {
        float distance = Vector2.Distance(from, to);
        int steps = (int)MathF.Ceiling(distance / (_tileSize * 0.25f));
        bool overWater = false;
        for (int i = 0; i <= steps; i++)
        {
            Vector2 point = Vector2.Lerp(from, to, steps == 0 ? 1f : (float)i / steps);
            int x = (int)MathF.Floor(point.X / _tileSize);
            int y = (int)MathF.Floor(point.Y / _tileSize);
            bool water = WaterWading.IsWater(_chunkWorld.GetTileAtWorld(x, y).Biome);
            if (!overWater && water)
            {
                overWater = true;
                if (!_combat.HasLineOfSight(from, point))
                {
                    return false;
                }
            }

            if (overWater && (_chunkWorld.Buildings.IsSolidAt(x, y) || (!water && _chunkWorld.GetTileAtWorld(x, y).IsSolid)))
            {
                return false;
            }
        }

        return true;
    }

    private void QueueFishingStatusLocked(ulong connectionId, FishingPhase phase, int tileX, int tileY, uint itemId) =>
        _outbound.Pending.FishingStatuses.Add(new OutboundFishingStatus(connectionId, phase, tileX, tileY, itemId));
}
