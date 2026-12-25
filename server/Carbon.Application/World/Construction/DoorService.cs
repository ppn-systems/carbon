// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Persistence;
using Carbon.Application.World.Players;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Construction;

/// <summary>
/// Doors: a player's hold-open/close toggle and the per-tick auto-open for permitted players walking up to a door
/// (ADR-046). Never takes a lock; call the <c>*Locked</c> members under the world lock. Allocation-free per tick.
/// </summary>
internal sealed class DoorService
{
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly ConstructionService _construction;
    private readonly GroundLootService _groundLoot;
    private readonly WorldPersistenceFlusher _flusher;
    private readonly Func<int, int, bool> _isLivingEntityOnTile;
    private readonly Func<int, int, bool> _isHostileNearDoor;
    private readonly Func<int, int, bool> _isTileBlocked;
    private readonly float _tileSize;
    private readonly List<DoorActor> _actorsScratch = new(8);

    public DoorService(
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        ConstructionService construction,
        GroundLootService groundLoot,
        WorldPersistenceFlusher flusher,
        Func<int, int, bool> isLivingEntityOnTile,
        Func<int, int, bool> isHostileNearDoor,
        float tileSize)
    {
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
        _construction = construction ?? throw new ArgumentNullException(nameof(construction));
        _groundLoot = groundLoot ?? throw new ArgumentNullException(nameof(groundLoot));
        _flusher = flusher ?? throw new ArgumentNullException(nameof(flusher));
        _isLivingEntityOnTile = isLivingEntityOnTile ?? throw new ArgumentNullException(nameof(isLivingEntityOnTile));
        _isHostileNearDoor = isHostileNearDoor ?? throw new ArgumentNullException(nameof(isHostileNearDoor));
        _tileSize = tileSize;

        // Cached once: a method-group conversion per tick would allocate a delegate on the hot path.
        _isTileBlocked = this.IsTileBlocked;
    }

    /// <summary>
    /// Closes an open door, however it was opened, and holds a closed one open; closing suppresses its auto-open for a while. Marks the
    /// chunk dirty. Call under the world lock.
    /// </summary>
    /// <returns><see langword="false"/> when there is no door on the tile.</returns>
    public bool TryToggleLocked(int tileX, int tileY, out StructureTile updated, out uint revision)
    {
        revision = 0;
        if (!_chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile existing) ||
            existing.Category != StructureCategory.Door)
        {
            updated = default;
            return false;
        }

        DoorState targetState = existing.DoorState == DoorState.Closed ? DoorState.HoldOpen : DoorState.Closed;
        if (!_chunkWorld.Buildings.SetDoorState(tileX, tileY, targetState, out updated))
        {
            return false;
        }

        if (targetState == DoorState.Closed)
        {
            _construction.SuppressDoorAutoOpen(tileX, tileY);
        }

        int cx = Chunk2D.ToChunkCoord(tileX);
        int cy = Chunk2D.ToChunkCoord(tileY);
        _ = _flusher.DirtyChunks.Add(Chunk2D.PackKey(cx, cy));
        if (_chunkWorld.TryGetDelta(cx, cy, out ChunkDelta? delta) && delta is not null)
        {
            revision = delta.Revision;
        }

        return true;
    }

    /// <summary>
    /// Closes the doors that opened by themselves before the world was saved: their closing timers lived in memory. Held
    /// doors stay open, and a furnace is not a door. Call once the saved chunks are loaded, under the world lock.
    /// </summary>
    public void CloseAutoOpenedLocked()
    {
        List<(int X, int Y)> open = [];
        ReadOnlySpan<ChunkDelta> deltas = _chunkWorld.Deltas;
        for (int d = 0; d < deltas.Length; d++)
        {
            ChunkDelta delta = deltas[d];
            foreach (KeyValuePair<int, StructureTile> kvp in delta.Buildings.Structures)
            {
                if (kvp.Value.Category == StructureCategory.Door && kvp.Value.DoorState == DoorState.Open)
                {
                    open.Add(((delta.ChunkX * Chunk2D.Size) + (kvp.Key % Chunk2D.Size), (delta.ChunkY * Chunk2D.Size) + (kvp.Key / Chunk2D.Size)));
                }
            }
        }

        foreach ((int x, int y) in open)
        {
            if (_chunkWorld.Buildings.SetDoorState(x, y, DoorState.Closed, out _))
            {
                _ = _flusher.DirtyChunks.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y)));
            }
        }
    }

    /// <summary>Opens and closes auto doors around the living players. Call on the tick, under the world lock.</summary>
    public void StepAutoDoorsLocked()
    {
        _actorsScratch.Clear();
        float invTile = 1f / _tileSize;
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            PlayerState state = kvp.Value;
            if (state.IsDead || !_simulation.Entities.IsAlive(state.Entity) || !_simulation.Entities.HasTransform(state.Entity))
            {
                continue;
            }

            Vector2 pos = _simulation.Entities.GetTransform(state.Entity).Position;
            _actorsScratch.Add(new DoorActor(
                ConstructionService.OwnerIdOf(state.SourceCharacter.Id),
                (int)MathF.Floor(pos.X * invTile),
                (int)MathF.Floor(pos.Y * invTile),
                pos.X,
                pos.Y));
        }

        _construction.StepDoors(CollectionsMarshal.AsSpan(_actorsScratch), _isTileBlocked, _isHostileNearDoor);
    }

    private bool IsTileBlocked(int tileX, int tileY) =>
        _isLivingEntityOnTile(tileX, tileY) || _groundLoot.HasLootAtTile(tileX, tileY, _tileSize);
}
