// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Caverns.Motherlodes;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Props;

/// <summary>What a tool swing can meet: a standing prop on the aimed or probed tiles, else a structure at the aim.</summary>
internal sealed class PropSwingTarget
{
    private readonly ChunkWorld2D _chunkWorld;
    private readonly float _tileSize;
    private readonly Func<Entity, int, int, bool> _isInSight;

    /// <summary>Initializes a new instance of the <see cref="PropSwingTarget"/> class.</summary>
    /// <param name="chunkWorld">The world's tiles.</param>
    /// <param name="tileSize">World units per tile.</param>
    /// <param name="isInSight">Whether no wall hides a tile from an entity.</param>
    public PropSwingTarget(ChunkWorld2D chunkWorld, float tileSize, Func<Entity, int, int, bool> isInSight)
    {
        _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
        _tileSize = tileSize;
        _isInSight = isInSight ?? throw new ArgumentNullException(nameof(isInSight));
    }

    /// <summary>Gets whether the tile's center is within a tool swing of <paramref name="playerPos"/> (<see cref="ToolReach"/>).</summary>
    public bool IsWithinReach(Vector2 playerPos, int tileX, int tileY) => ToolReach.IsWithin(playerPos, tileX, tileY, _tileSize);

    /// <summary>Writes the tiles a swing tries, the aimed one first (<see cref="ToolReach.CollectSwingTiles"/>).</summary>
    public void CollectTiles(PlayerState state, Vector2 attackerPos, Vector2 aimDir, Span<(int X, int Y)> tiles)
    {
        ArgumentNullException.ThrowIfNull(state);
        ToolReach.CollectSwingTiles(state.PendingAttackAim, attackerPos, aimDir, _tileSize, tiles);
    }

    /// <summary>
    /// Gets the prop on the tile when it stands, can be destroyed and is not behind a standing cracked wall (ADR-228 D11).
    /// </summary>
    public bool TryGetStandingProp(int tileX, int tileY, out MapProp prop)
    {
        prop = default;
        return !HiddenChambers.Hides(_chunkWorld, tileX, tileY) &&
            _chunkWorld.Props.TryGetPropAt(tileX, tileY, out prop) &&
            prop.Type != MapPropKind.None &&
            !prop.Destructibility.IsDestroyed &&
            prop.Destructibility.IsDestructible;
    }

    /// <summary>
    /// Finds what a swing at a tile strikes: the standing prop on it, or the motherlode that reaches over it (ADR-194 D7).
    /// </summary>
    /// <param name="tileX">The tile swung at.</param>
    /// <param name="tileY">The tile swung at.</param>
    /// <param name="anchor">The tile the prop stands on, where the blow lands.</param>
    /// <param name="prop">The prop.</param>
    public bool TryFindStandingProp(int tileX, int tileY, out (int X, int Y) anchor, out MapProp prop)
    {
        anchor = (tileX, tileY);
        if (this.TryGetStandingProp(tileX, tileY, out prop))
        {
            return true;
        }

        return MotherlodeFootprint.TryFindAnchor(_chunkWorld, tileX, tileY, out anchor) &&
            this.TryGetStandingProp(anchor.X, anchor.Y, out prop);
    }

    /// <summary>Gets the structure on the tile when the entity sees it.</summary>
    public bool TryGetStructure(Entity entity, int tileX, int tileY, out StructureTile structure) =>
        _chunkWorld.Buildings.TryGetStructure(tileX, tileY, out structure) &&
        structure.Type != StructureKind.None &&
        _isInSight(entity, tileX, tileY);

    /// <summary>
    /// Whether a swing from <paramref name="attackerPos"/> towards <paramref name="aimDir"/> reaches something it would
    /// strike. Changes nothing (ADR-033 amendment: only a swing that connects costs stamina).
    /// </summary>
    public bool HasStrikeTarget(PlayerState state, Vector2 attackerPos, Vector2 aimDir)
    {
        Span<(int X, int Y)> tiles = stackalloc (int X, int Y)[ToolReach.SwingTileCount];
        this.CollectTiles(state, attackerPos, aimDir, tiles);
        for (int i = 0; i < tiles.Length; i++)
        {
            if (this.IsWithinReach(attackerPos, tiles[i].X, tiles[i].Y) && this.TryFindStandingProp(tiles[i].X, tiles[i].Y, out _, out _))
            {
                return true;
            }
        }

        return this.TryGetStructure(state.Entity, tiles[0].X, tiles[0].Y, out _);
    }
}
