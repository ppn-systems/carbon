// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Hosting;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Props;

/// <summary>
/// What a strike does to the world's tile: damages the prop, schedules its regrowth (ADR-040; stone and ore never come
/// back), leaves what stands of a felled tree and marks the chunk dirty. Called only under the world lock.
/// </summary>
internal sealed class PropDamage
{
    private readonly ChunkWorld2D _chunkWorld;
    private readonly Func<TreeGrowthRules> _treeRules;
    private readonly Func<MapPropKind, ulong> _regrowDelayTicks;
    private readonly IWorldClock _clock;
    private readonly int _tickRate;
    private readonly HashSet<long> _dirtyChunks;

    /// <summary>Initializes a new instance of the <see cref="PropDamage"/> class.</summary>
    /// <param name="chunkWorld">The world's tiles.</param>
    /// <param name="treeRules">The growth stages of trees as they are when read.</param>
    /// <param name="regrowDelayTicks">Ticks until a destroyed prop comes back; 0 never.</param>
    /// <param name="clock">The world clock.</param>
    /// <param name="tickRate">World ticks per second.</param>
    /// <param name="dirtyChunks">Chunks to save.</param>
    public PropDamage(
        ChunkWorld2D chunkWorld,
        Func<TreeGrowthRules> treeRules,
        Func<MapPropKind, ulong> regrowDelayTicks,
        IWorldClock clock,
        int tickRate,
        HashSet<long> dirtyChunks)
    {
        _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
        _treeRules = treeRules ?? throw new ArgumentNullException(nameof(treeRules));
        _regrowDelayTicks = regrowDelayTicks ?? throw new ArgumentNullException(nameof(regrowDelayTicks));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _tickRate = tickRate;
        _dirtyChunks = dirtyChunks ?? throw new ArgumentNullException(nameof(dirtyChunks));
    }

    /// <summary>Gets the growth stages of trees.</summary>
    public TreeGrowthRules Trees => _treeRules();

    /// <summary>Gets the delta revision of the chunk holding the tile (0 when unmodified).</summary>
    public uint ChunkRevision(int tileX, int tileY) =>
        _chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) && delta is not null
            ? delta.Revision
            : 0U;

    /// <summary>
    /// Damages the prop on the tile; <see langword="false"/> when it takes no damage from this. A tree does not respawn
    /// whole: a felled one becomes a stump (ADR-040 D1).
    /// </summary>
    public bool TryDamage(int tileX, int tileY, MapPropKind type, float damage, byte tier, out MapProp updated)
    {
        ulong delay = MapProp.IsTree(type) ? 0UL : _regrowDelayTicks(type);
        ulong respawnAt = delay > 0UL ? _clock.CurrentTick + delay : 0UL;
        return this.Damage(tileX, tileY, damage, tier, respawnAt, out updated);
    }

    /// <summary>Breaks the prop on the tile for good, as Creative Mode does.</summary>
    public bool TryClear(int tileX, int tileY, float damage, byte tier, in MapProp existing, out MapProp updated)
    {
        if (!this.Damage(tileX, tileY, damage, tier, 0UL, out updated))
        {
            return false;
        }

        if (MapProp.IsTree(existing.Type) && existing.GrowthStage == TreeGrowthStage.Mature && updated.Destructibility.IsDestroyed &&
            _chunkWorld.TrySetTreeStageAt(tileX, tileY, TreeGrowthStage.Stump, updated.Destructibility, nextStageTick: 0UL, out MapProp cleared))
        {
            updated = cleared;
        }

        return true;
    }

    /// <summary>
    /// A tree broke: a felled mature tree leaves a stump, which grows back; a stump dug up or a smaller tree cut clears the
    /// tile. Returns what stands there now.
    /// </summary>
    public MapProp LeaveWhatStands(int tileX, int tileY, in MapProp existing, in MapProp broken)
    {
        (TreeGrowthStage stage, PropDestructibility state, ulong growsAt) =
            this.Trees.AfterBreaking(existing.Type, existing.GrowthStage, broken.Destructibility, _clock.CurrentTick, _tickRate);
        return _chunkWorld.TrySetTreeStageAt(tileX, tileY, stage, state, growsAt, out MapProp after) ? after : broken;
    }

    private bool Damage(int tileX, int tileY, float damage, byte tier, ulong respawnAt, out MapProp updated)
    {
        if (!_chunkWorld.TryDamagePropAt(tileX, tileY, damage, tier, respawnAt, out updated))
        {
            return false;
        }

        _ = _dirtyChunks.Add(Chunk2D.PackKey(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY)));
        return true;
    }
}
