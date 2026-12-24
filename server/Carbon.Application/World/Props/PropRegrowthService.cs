// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Props;

/// <summary>
/// Trees and props that grow back (ADR-040): how long a destroyed one stays gone, where it may return and the saplings
/// players plant. Call under the world lock, except <see cref="TryPlantSapling"/>, which takes it.
/// </summary>
internal sealed class PropRegrowthService
{
    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly float _tileSize;
    private readonly ushort _tickRate;
    private readonly Func<ItemRules> _itemRules;
    private readonly OutboundTickBuffer _outbound;
    private readonly Action<int, int> _markTileDirty;
    private readonly Func<int, int, (int Offset, int Count)> _appendTileRecipients;
    private readonly Func<Entity, int, int, bool> _isWithinInteractRange;
    private readonly IWorldClock _clock;
    private readonly ICharacterChanges _changes;
    private readonly Func<int, int, bool> _isPropTileBlocked;
    private readonly Func<int, int, bool> _isPropTileWatched;
    private readonly List<(int TileX, int TileY, uint Revision, float Durability, TreeGrowthStage Stage)> _respawnedPropsScratch = new(16);

    public PropRegrowthService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        PropRegrowthRules rules,
        float tileSize,
        ushort tickRate,
        Func<ItemRules> itemRules,
        OutboundTickBuffer outbound,
        Action<int, int> markTileDirty,
        Func<int, int, (int Offset, int Count)> appendTileRecipients,
        Func<Entity, int, int, bool> isWithinInteractRange,
        IWorldClock clock,
        ICharacterChanges changes)
    {
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        this.Rules = rules;
        _tileSize = tileSize;
        _tickRate = tickRate;
        _itemRules = itemRules;
        _outbound = outbound;
        _markTileDirty = markTileDirty;
        _appendTileRecipients = appendTileRecipients;
        _isWithinInteractRange = isWithinInteractRange;
        _clock = clock;
        _changes = changes;
        _isPropTileBlocked = this.IsPropTileBlockedLocked;
        _isPropTileWatched = this.IsPropTileWatchedLocked;
    }

    /// <summary>Gets or sets the rules in force (hot reloadable). Read and write under the world lock.</summary>
    public PropRegrowthRules Rules { get; set; }

    /// <summary>Once a second, brings back the props that are due and stages them for those who see them.</summary>
    public void StepLocked()
    {
        if ((_clock.CurrentTick % _tickRate) == 0UL)
        {
            _respawnedPropsScratch.Clear();
            if (_chunkWorld.ProcessPropRespawns(_clock.CurrentTick, this.Rules, _tickRate, _isPropTileBlocked, _isPropTileWatched, _respawnedPropsScratch) > 0)
            {
                for (int i = 0; i < _respawnedPropsScratch.Count; i++)
                {
                    (int rtx, int rty, _, float durability, TreeGrowthStage stage) = _respawnedPropsScratch[i];
                    _markTileDirty(rtx, rty);
                    (int offset, int count) = _appendTileRecipients(rtx, rty);
                    if (count > 0)
                    {
                        _outbound.Pending.PropChanges.Add(new OutboundPropChange(
                            offset,
                            count,
                            rtx,
                            rty,
                            durability,
                            IsDestroyed: false,
                            stage));
                    }
                }
            }
        }
    }

    /// <summary>
    /// Ticks until a destroyed prop of <paramref name="type"/> on a world tile comes back (ADR-040): starter forage in the
    /// spawn clearing after its short delay, flora after its <c>props.json</c> delay, stone and ore never (0).
    /// Trees felled before the growth stages existed (legacy rows) come back after the stump stage's time.
    /// </summary>
    public ulong PropRegrowDelayTicksLocked(MapPropKind type, int tileX, int tileY)
    {
        _ = (tileX, tileY);
        return MapProp.IsTree(type)
            ? this.Rules.Trees.StageTicks(TreeGrowthStage.Stump, _tickRate)
            : this.Rules.DelayTicks(type, _tickRate);
    }

    /// <summary>Whether a living player stands on the world tile, so a prop due there waits instead of growing into them.</summary>
    private bool IsPropTileBlockedLocked(int tileX, int tileY)
    {
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            PlayerState state = kvp.Value;
            if (!_simulation.Entities.IsAlive(state.Entity) || !_simulation.Entities.HasTransform(state.Entity))
            {
                continue;
            }

            Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
            if ((int)MathF.Floor(position.X / _tileSize) == tileX && (int)MathF.Floor(position.Y / _tileSize) == tileY)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether a living player is within <c>trees.deferWithinTiles</c> of the tile, so a tree there grows its next stage
    /// later, out of their sight (ADR-040 D6).
    /// </summary>
    private bool IsPropTileWatchedLocked(int tileX, int tileY)
    {
        int radius = this.Rules.Trees.DeferWithinTiles;
        if (radius <= 0)
        {
            return false;
        }

        float reach = (radius + 0.5f) * _tileSize;
        Vector2 center = new((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize);
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            PlayerState state = kvp.Value;
            if (_simulation.Entities.IsAlive(state.Entity) && _simulation.Entities.HasTransform(state.Entity) &&
                Vector2.DistanceSquared(_simulation.Entities.GetTransform(state.Entity).Position, center) <= reach * reach)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Debug screenshots (<c>CARBON_DEBUG_TREE_STAGES</c>): the trees nearest the spawn, out to 14 tiles, start at
    /// stump, sapling, young and mature in turn, and never grow on, so every stage is in view.
    /// </summary>
    public int StageTreesAroundLocked(int spawnX, int spawnY)
    {
        List<(int Distance, int X, int Y, MapPropKind Type)> trees = [];
        for (int dy = -14; dy <= 14; dy++)
        {
            for (int dx = -14; dx <= 14; dx++)
            {
                if (_chunkWorld.TryGetPropAt(spawnX + dx, spawnY + dy, out MapProp prop) && MapProp.IsTree(prop.Type) && !prop.Destructibility.IsDestroyed)
                {
                    trees.Add(((dx * dx) + (dy * dy), spawnX + dx, spawnY + dy, prop.Type));
                }
            }
        }

        trees.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        ReadOnlySpan<TreeGrowthStage> cycle = [TreeGrowthStage.Stump, TreeGrowthStage.Sapling, TreeGrowthStage.Young, TreeGrowthStage.Mature];
        int staged = 0;
        for (int i = 0; i < trees.Count; i++)
        {
            TreeGrowthStage stage = cycle[i % cycle.Length];
            if (stage != TreeGrowthStage.Mature &&
                _chunkWorld.TrySetTreeStageAt(trees[i].X, trees[i].Y, stage, this.Rules.Trees.StateOf(trees[i].Type, stage), 0UL, out _))
            {
                staged++;
            }
        }

        return staged;
    }

    /// <summary>Plants the held sapling for the player of a connection.</summary>
    /// <returns>
    /// <see cref="OpStatus.Ok"/>; <see cref="OpStatus.OutOfRange"/> beyond build reach; <see cref="OpStatus.NotFound"/>
    /// when no sapling is held; <see cref="OpStatus.Invalid"/> on unsuitable ground; <see cref="OpStatus.Conflict"/> on an
    /// occupied tile; <see cref="OpStatus.Forbidden"/> when not in the world.
    /// </returns>
    public OpStatus TryPlantSapling(ulong connectionId, int tileX, int tileY)
    {
        lock (_gate)
        {
            return _players.TryGetByConnection(connectionId, out PlayerState? state)
                ? this.PlantSaplingLocked(state, tileX, tileY)
                : OpStatus.Forbidden;
        }
    }

    public OpStatus PlantSaplingLocked(PlayerState state, int tileX, int tileY)
    {
        if (!_isWithinInteractRange(state.Entity, tileX, tileY))
        {
            return OpStatus.OutOfRange;
        }

        ushort slotIndex = state.Session.SelectedHotbarSlot;
        ItemSlot held = slotIndex < state.Inventory.Capacity ? state.Inventory.GetSlot(slotIndex) : ItemSlot.Empty;
        if (held.IsEmpty || !_itemRules().ItemCatalog.TryGetByCode(PropHarvestService.SaplingCode, out ItemCatalogEntry? sapling) || held.ItemId != sapling.Id)
        {
            return OpStatus.NotFound;
        }

        PlantOutcome result = _chunkWorld.TryPlantTree(tileX, tileY, this.Rules, _clock.CurrentTick, _tickRate, out MapProp planted);
        if (result != PlantOutcome.Planted)
        {
            return result == PlantOutcome.Occupied ? OpStatus.Conflict : OpStatus.Invalid;
        }

        _ = state.Inventory.TryConsumeOne(slotIndex, out ItemSlot left);
        _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, slotIndex, left));
        _changes.MarkDirty(state, inventoryChanged: true);
        _changes.MarkExchanged(state);
        _markTileDirty(tileX, tileY);
        (int offset, int count) = _appendTileRecipients(tileX, tileY);
        if (count > 0)
        {
            _outbound.Pending.PropChanges.Add(new OutboundPropChange(
                offset, count, tileX, tileY, planted.Destructibility.CurrentDurability, IsDestroyed: false, TreeGrowthStage.Sapling));
        }

        return OpStatus.Ok;
    }

    /// <summary>
    /// Debug screenshots (<c>CARBON_DEBUG_PLANTED_GROVE</c>): saplings planted on every other tile of a 7 × 3 patch south
    /// of the spawn, every second one grown to a young tree, through the same rules as a player planting them.
    /// </summary>
    public int PlantGroveLocked(int spawnX, int spawnY)
    {
        int planted = 0;
        for (int dy = 3; dy <= 7; dy += 2)
        {
            for (int dx = -6; dx <= 6; dx += 2)
            {
                int x = spawnX + dx;
                int y = spawnY + dy;
                if (_chunkWorld.TryPlantTree(x, y, this.Rules, _clock.CurrentTick, _tickRate, out MapProp sapling) != PlantOutcome.Planted)
                {
                    continue;
                }

                if ((planted++ & 1) == 1)
                {
                    _ = _chunkWorld.TrySetTreeStageAt(x, y, TreeGrowthStage.Young, this.Rules.Trees.StateOf(sapling.Type, TreeGrowthStage.Young), 0UL, out _);
                }
            }
        }

        return planted;
    }
}
