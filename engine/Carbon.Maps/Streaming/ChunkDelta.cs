// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.Maps.Streaming;

/// <summary>
/// Player-made changes to one chunk on top of its deterministic, seed-generated baseline.
/// A chunk is regenerated from the seed whenever it is (re)loaded, and its delta is then re-applied,
/// so edits survive eviction. Deltas are also the unit persisted to storage and sent over the wire.
/// </summary>
public sealed class ChunkDelta
{
    private readonly Dictionary<int, MapTile> _tiles = new();
    private readonly Dictionary<int, PropDestructibility> _propStates = new();
    private readonly Dictionary<int, ulong> _propRespawnTicks = new();
    private readonly Dictionary<int, TreeGrowth> _propStages = new();
    private readonly Dictionary<int, MapPropKind> _planted = new();
    private readonly ReadOnlyDictionary<int, MapPropKind> _plantedView;
    private readonly HashSet<int> _noRoof = new();
    private readonly ReadOnlySet<int> _noRoofView;
    private readonly Dictionary<int, StructureTile> _structures = new();
    private readonly Dictionary<int, ConstructionSite> _sites = new();
    private readonly Dictionary<int, StructureRecord> _records = new();
    private readonly Dictionary<int, FurnaceState> _furnaces = new();
    private readonly Dictionary<int, ChestState> _chests = new();
    private readonly Dictionary<int, DefenceRuin> _ruins = new();
    private readonly Dictionary<(int Index, ulong OwnerId), DefenceMark> _marks = new();
    private readonly ReadOnlyDictionary<int, MapTile> _tilesView;
    private readonly ReadOnlyDictionary<int, PropDestructibility> _propStatesView;
    private readonly ReadOnlyDictionary<int, StructureTile> _structuresView;
    private readonly ReadOnlyDictionary<int, ConstructionSite> _sitesView;
    private readonly ReadOnlyDictionary<int, StructureRecord> _recordsView;

    /// <summary>Initializes a new instance of the <see cref="ChunkDelta"/> class.</summary>
    /// <param name="chunkX">Chunk X coordinate.</param>
    /// <param name="chunkY">Chunk Y coordinate.</param>
    public ChunkDelta(int chunkX, int chunkY)
    {
        this.ChunkX = chunkX;
        this.ChunkY = chunkY;
        _tilesView = _tiles.AsReadOnly();
        _propStatesView = _propStates.AsReadOnly();
        _structuresView = _structures.AsReadOnly();
        _sitesView = _sites.AsReadOnly();
        _recordsView = _records.AsReadOnly();
        _plantedView = _planted.AsReadOnly();
        _noRoofView = new(_noRoof);
    }

    /// <summary>Gets the chunk X coordinate.</summary>
    public int ChunkX { get; }

    /// <summary>Gets the chunk Y coordinate.</summary>
    public int ChunkY { get; }

    /// <summary>Gets the packed chunk key.</summary>
    public long Key => Chunk2D.PackKey(this.ChunkX, this.ChunkY);

    /// <summary>
    /// Gets a monotonically increasing revision, bumped on every change. Clients compare it to decide
    /// whether their cached copy of the chunk is stale.
    /// </summary>
    public uint Revision { get; private set; }

    /// <summary>Gets the overridden tiles, keyed by local index (<c>localY * Chunk2D.Size + localX</c>).</summary>
    public ReadOnlyDictionary<int, MapTile> Tiles => _tilesView;

    /// <summary>Gets the overridden prop states, keyed by the local index of the tile the prop is anchored on.</summary>
    public ReadOnlyDictionary<int, PropDestructibility> PropStates => _propStatesView;

    /// <summary>Gets the constructed structures in this chunk, keyed by local tile index (<c>localY * Chunk2D.Size + localX</c>).</summary>
    public ReadOnlyDictionary<int, StructureTile> Structures => _structuresView;

    /// <summary>
    /// Gets the construction sites (blueprints / frames) anchored in this chunk, keyed by the local index of the anchor tile.
    /// Treat the values as read-only snapshots.
    /// </summary>
    public ReadOnlyDictionary<int, ConstructionSite> Sites => _sitesView;

    /// <summary>Gets the ownership / footprint records of completed structure tiles, keyed by local tile index.</summary>
    public ReadOnlyDictionary<int, StructureRecord> StructureRecords => _recordsView;

    /// <summary>Gets a value indicating whether the delta holds no changes.</summary>
    public bool IsEmpty => _tiles.Count == 0 && _propStates.Count == 0 && _structures.Count == 0 && _sites.Count == 0 && _records.Count == 0 &&
        _planted.Count == 0 && _noRoof.Count == 0 && _furnaces.Count == 0 && _chests.Count == 0 &&
        _ruins.Count == 0 && _marks.Count == 0;

    /// <summary>
    /// Gets the structures broken in a running battle, keyed by the local index of their anchor (ADR-096). Server-side
    /// state like <see cref="Furnaces"/>: persisted, never replicated, and changing it does not bump <see cref="Revision"/>.
    /// </summary>
    public IReadOnlyDictionary<int, DefenceRuin> Ruins => _ruins;

    /// <summary>
    /// Gets the battle marks of guard post tiles, keyed by local tile index and plot owner (ADR-096), so another owner's
    /// battle on the same tile keeps an earlier cooldown.
    /// </summary>
    public IReadOnlyDictionary<(int Index, ulong OwnerId), DefenceMark> DefenceMarks => _marks;

    /// <summary>Records a broken structure on its anchor tile.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="ruin">The structure.</param>
    public void SetRuin(int localX, int localY, DefenceRuin ruin) => _ruins[ToLocalIndex(localX, localY)] = ruin;

    /// <summary>Forgets the broken structure anchored on a tile (it was built again).</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <returns><see langword="true"/> when there was one.</returns>
    public bool RemoveRuin(int localX, int localY) => _ruins.Remove(ToLocalIndex(localX, localY));

    /// <summary>Records the battle mark of a tile.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="mark">The mark.</param>
    public void SetDefenceMark(int localX, int localY, in DefenceMark mark) =>
        _marks[(ToLocalIndex(localX, localY), mark.OwnerId)] = mark;

    /// <summary>Drops the battle mark an owner has on a tile.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="ownerId">Plot owner.</param>
    public void RemoveDefenceMark(int localX, int localY, ulong ownerId) => _ = _marks.Remove((ToLocalIndex(localX, localY), ownerId));

    /// <summary>
    /// Gets the contents of the furnaces standing in this chunk (ADR-053), keyed by local tile index. Server-side state:
    /// it is persisted with the delta but never replicated in chunk packets, and changing it does not bump
    /// <see cref="Revision"/>.
    /// </summary>
    public IReadOnlyDictionary<int, FurnaceState> Furnaces => _furnaces;

    /// <summary>Gets the furnace contents on a tile.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="state">The contents, when the tile holds any.</param>
    /// <returns><see langword="true"/> when the furnace on the tile holds anything.</returns>
    public bool TryGetFurnace(int localX, int localY, out FurnaceState state) => _furnaces.TryGetValue(ToLocalIndex(localX, localY), out state);

    /// <summary>Stores the furnace contents on a tile; an empty furnace is dropped. Does not bump <see cref="Revision"/>.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="state">The contents.</param>
    public void SetFurnace(int localX, int localY, in FurnaceState state)
    {
        int key = ToLocalIndex(localX, localY);
        if (state.IsEmpty)
        {
            _ = _furnaces.Remove(key);
        }
        else
        {
            _furnaces[key] = state;
        }
    }

    /// <summary>
    /// Gets the contents of storage chests standing in this chunk (ADR-072), keyed by local tile index. Server-side
    /// state: persisted with the delta, never replicated in chunk packets, and changing it does not bump <see cref="Revision"/>.
    /// </summary>
    public IReadOnlyDictionary<int, ChestState> Chests => _chests;

    /// <summary>Gets the chest contents on a tile.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="state">The contents, when the tile holds any.</param>
    /// <returns><see langword="true"/> when the chest on the tile holds any items.</returns>
    public bool TryGetChest(int localX, int localY, [NotNullWhen(true)] out ChestState? state) =>
        _chests.TryGetValue(ToLocalIndex(localX, localY), out state);

    /// <summary>Stores the chest contents on a tile; an empty or null chest is dropped. Does not bump <see cref="Revision"/>.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="state">The chest contents.</param>
    public void SetChest(int localX, int localY, ChestState? state)
    {
        int key = ToLocalIndex(localX, localY);
        if (state is null || state.IsEmpty)
        {
            _ = _chests.Remove(key);
        }
        else
        {
            _chests[key] = state.Clone();
        }
    }

    /// <summary>
    /// Gets the trees players planted on tiles that had no prop (ADR-040 D1), keyed by local tile index. They are added to
    /// the chunk when it is built; their growth is an ordinary prop state.
    /// </summary>
    public ReadOnlyDictionary<int, MapPropKind> PlantedProps => _plantedView;

    /// <summary>Gets the local tile indices explicitly marked as no-roof zones (ADR-046 D3).</summary>
    public ReadOnlySet<int> NoRoofTiles => _noRoofView;

    /// <summary>Gets whether the tile at local coordinates is marked as a no-roof zone.</summary>
    public bool IsNoRoof(int localX, int localY) => _noRoof.Contains(ToLocalIndex(localX, localY));

    /// <summary>Marks or clears a tile as a no-roof zone within this chunk delta.</summary>
    public void SetNoRoof(int localX, int localY, bool noRoof)
    {
        int key = ToLocalIndex(localX, localY);
        bool changed = noRoof ? _noRoof.Add(key) : _noRoof.Remove(key);
        if (changed)
        {
            this.Revision++;
        }
    }

    /// <summary>Records a tree a player planted on a tile that had no prop.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="type">The tree type it grows into.</param>
    public void SetPlanted(int localX, int localY, MapPropKind type)
    {
        _planted[ToLocalIndex(localX, localY)] = type;
        this.Revision++;
    }

    /// <summary>Converts local tile coordinates into the delta's local index.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <returns>The local index.</returns>
    public static int ToLocalIndex(int localX, int localY) => (localY * Chunk2D.Size) + localX;

    /// <summary>Records a tile override.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="tile">The new tile.</param>
    public void SetTile(int localX, int localY, in MapTile tile)
    {
        _tiles[ToLocalIndex(localX, localY)] = tile;
        this.Revision++;
    }

    /// <summary>Records a prop state override (damage, destruction).</summary>
    /// <param name="localX">Local tile X of the prop anchor.</param>
    /// <param name="localY">Local tile Y of the prop anchor.</param>
    /// <param name="state">The new prop state.</param>
    public void SetPropState(int localX, int localY, PropDestructibility state) =>
        this.SetPropState(localX, localY, state, respawnAtTick: 0);

    /// <summary>Records a prop state override with an optional simulation respawn tick.</summary>
    /// <param name="localX">Local tile X of the prop anchor.</param>
    /// <param name="localY">Local tile Y of the prop anchor.</param>
    /// <param name="state">The new prop state.</param>
    /// <param name="respawnAtTick">World tick after which the destroyed prop state expires (0 = permanent).</param>
    public void SetPropState(int localX, int localY, PropDestructibility state, ulong respawnAtTick) =>
        this.SetPropState(localX, localY, state, respawnAtTick, default);

    /// <summary>
    /// Records a prop state override with its tree growth stage (ADR-040 D1) and an optional tick: for a destroyed prop,
    /// when it comes back; for a growing tree (any stage but mature), when it grows into the next stage.
    /// </summary>
    /// <param name="localX">Local tile X of the prop anchor.</param>
    /// <param name="localY">Local tile Y of the prop anchor.</param>
    /// <param name="state">The new prop state.</param>
    /// <param name="respawnAtTick">The tick it comes back or grows (0 = never).</param>
    /// <param name="growth">The tree growth stage and type (<c>default</c>, mature, for every other prop).</param>
    public void SetPropState(int localX, int localY, PropDestructibility state, ulong respawnAtTick, TreeGrowth growth)
    {
        int key = ToLocalIndex(localX, localY);
        _propStates[key] = state;
        if (growth.Stage == TreeGrowthStage.Mature)
        {
            _ = _propStages.Remove(key);
        }
        else
        {
            _propStages[key] = growth;
        }

        if ((state.IsDestroyed || growth.Stage != TreeGrowthStage.Mature) && respawnAtTick > 0)
        {
            _propRespawnTicks[key] = respawnAtTick;
        }
        else
        {
            _ = _propRespawnTicks.Remove(key);
        }

        this.Revision++;
    }

    /// <summary>Gets the tree growth recorded for the prop on a local tile index (<c>default</c>, mature, when none is).</summary>
    /// <param name="key">Local tile index.</param>
    /// <returns>The stage and tree type.</returns>
    public TreeGrowth GrowthAt(int key) => _propStages.TryGetValue(key, out TreeGrowth growth) ? growth : default;

    /// <summary>Gets the tree growth stage recorded for the prop on a local tile index (mature when none is).</summary>
    /// <param name="key">Local tile index.</param>
    /// <returns>The stage.</returns>
    public TreeGrowthStage GrowthStageAt(int key) => this.GrowthAt(key).Stage;

    /// <summary>Gets the number of destroyed props waiting for a scheduled respawn.</summary>
    public int PendingRespawnCount => _propRespawnTicks.Count;

    /// <summary>Gets the world tick a destroyed prop on the tile comes back at.</summary>
    /// <param name="localX">Local tile X of the prop anchor.</param>
    /// <param name="localY">Local tile Y of the prop anchor.</param>
    /// <param name="respawnAtTick">The scheduled tick.</param>
    /// <returns><see langword="true"/> when a respawn is scheduled (otherwise a destroyed prop is permanent).</returns>
    public bool TryGetRespawnTick(int localX, int localY, out ulong respawnAtTick) =>
        _propRespawnTicks.TryGetValue(ToLocalIndex(localX, localY), out respawnAtTick);

    /// <summary>
    /// Adds the local tile index of every destroyed prop whose scheduled respawn tick has arrived to <paramref name="due"/>.
    /// Changes nothing; complete each with <see cref="CompleteRespawn"/> or push it back with <see cref="DeferRespawn"/>.
    /// </summary>
    /// <param name="currentTick">Current world simulation tick.</param>
    /// <param name="due">Destination, not cleared.</param>
    /// <returns>The number of indices added.</returns>
    internal int CollectDueRespawns(ulong currentTick, List<int> due)
    {
        int added = 0;
        foreach (KeyValuePair<int, ulong> kvp in _propRespawnTicks)
        {
            if (kvp.Value <= currentTick)
            {
                due.Add(kvp.Key);
                added++;
            }
        }

        return added;
    }

    /// <summary>Drops the destroyed state of the prop on a local tile index, so the baseline prop stands again.</summary>
    /// <param name="key">Local tile index.</param>
    /// <returns><see langword="true"/> when a prop state was removed.</returns>
    internal bool CompleteRespawn(int key)
    {
        _ = _propRespawnTicks.Remove(key);
        _ = _propStages.Remove(key);
        if (!_propStates.Remove(key))
        {
            return false;
        }

        this.Revision++;
        return true;
    }

    /// <summary>Moves a scheduled respawn to a later tick (the tile is blocked now). Does not change the revision.</summary>
    /// <param name="key">Local tile index.</param>
    /// <param name="respawnAtTick">The new tick.</param>
    internal void DeferRespawn(int key, ulong respawnAtTick)
    {
        if (_propRespawnTicks.ContainsKey(key))
        {
            _propRespawnTicks[key] = respawnAtTick;
        }
    }

    /// <summary>Records or updates a constructed structure on a tile within the chunk.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="structure">The constructed structure state.</param>
    public void SetStructure(int localX, int localY, in StructureTile structure)
    {
        _structures[ToLocalIndex(localX, localY)] = structure;
        this.Revision++;
    }

    /// <summary>Removes a constructed structure from the chunk delta (e.g. after demolition).</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    public void RemoveStructure(int localX, int localY)
    {
        _ = _structures.Remove(ToLocalIndex(localX, localY));
        this.Revision++;
    }

    /// <summary>Records or updates a construction site anchored on a tile; the delta keeps its own snapshot copy.</summary>
    /// <param name="localX">Local tile X of the anchor.</param>
    /// <param name="localY">Local tile Y of the anchor.</param>
    /// <param name="site">The site state.</param>
    public void SetSite(int localX, int localY, ConstructionSite site)
    {
        ArgumentNullException.ThrowIfNull(site);
        int key = ToLocalIndex(localX, localY);
        if (!_sites.TryGetValue(key, out ConstructionSite? existing) || !existing.TryCopyFrom(site))
        {
            _sites[key] = site.Clone();
        }

        this.Revision++;
    }

    /// <summary>Removes a construction site (completed, cancelled).</summary>
    /// <param name="localX">Local tile X of the anchor.</param>
    /// <param name="localY">Local tile Y of the anchor.</param>
    public void RemoveSite(int localX, int localY)
    {
        _ = _sites.Remove(ToLocalIndex(localX, localY));
        this.Revision++;
    }

    /// <summary>Records the ownership / footprint metadata of a completed structure tile.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="record">The record.</param>
    public void SetStructureRecord(int localX, int localY, StructureRecord record)
    {
        _records[ToLocalIndex(localX, localY)] = record;
        this.Revision++;
    }

    /// <summary>Removes the ownership record of a structure tile.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    public void RemoveStructureRecord(int localX, int localY)
    {
        _ = _records.Remove(ToLocalIndex(localX, localY));
        this.Revision++;
    }

    /// <summary>
    /// Refreshes the cached wall connectivity mask of a recorded structure when an adjacent tile changes,
    /// without bumping <see cref="Revision"/>.
    /// </summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="connectivity">The recomputed wall connectivity mask.</param>
    internal void RefreshStructureConnectivity(int localX, int localY, WallConnectivityMask connectivity)
    {
        int key = ToLocalIndex(localX, localY);
        if (_structures.TryGetValue(key, out StructureTile existing))
        {
            _structures[key] = existing.WithConnectivity(connectivity);
        }
    }

    /// <summary>Overrides the revision, used when importing a persisted or received delta.</summary>
    /// <param name="revision">The stored revision.</param>
    public void RestoreRevision(uint revision) => this.Revision = revision;

    /// <summary>
    /// Gets the generator version the delta was recorded against. Edits only line up with the world they were
    /// made in: see <see cref="MigrateTo"/>.
    /// </summary>
    public ushort GeneratorVersion { get; private set; } = ProceduralWorldGenerator.GeneratorVersion;

    /// <summary>
    /// Returns this delta carried over to another generator version. Tile edits and constructed structures are kept:
    /// they are what players placed or dug and stay meaningful on any terrain. Natural prop states (chopped trees,
    /// mined ores) are dropped: the new generator may put different props on those tiles, so the old states would
    /// damage the wrong objects; resources simply grow back. Planted trees go with them (ADR-040): the new generator may
    /// put a prop on their tile. Faction-owned structures (generated villages) are dropped too and rebuilt from the new
    /// layout.
    /// </summary>
    /// <param name="generatorVersion">The target version.</param>
    /// <returns>This delta when the version already matches, otherwise a migrated copy.</returns>
    public ChunkDelta MigrateTo(ushort generatorVersion)
    {
        if (generatorVersion == this.GeneratorVersion)
        {
            return this;
        }

        ChunkDelta migrated = new(this.ChunkX, this.ChunkY) { GeneratorVersion = generatorVersion };
        foreach (KeyValuePair<int, MapTile> kvp in _tiles)
        {
            migrated._tiles[kvp.Key] = kvp.Value;
        }

        // Faction-owned structures (generated villages, ADR-025) are world content of the old generator: they are dropped
        // so the new generator's layout is materialized in their place.
        foreach (KeyValuePair<int, StructureTile> kvp in _structures)
        {
            if (!(_records.TryGetValue(kvp.Key, out StructureRecord owner) && StructureOwners.IsFaction(owner.OwnerId)))
            {
                migrated._structures[kvp.Key] = kvp.Value;
            }
        }

        foreach (KeyValuePair<int, ConstructionSite> kvp in _sites)
        {
            migrated._sites[kvp.Key] = kvp.Value.Clone();
        }

        foreach (KeyValuePair<int, StructureRecord> kvp in _records)
        {
            if (!StructureOwners.IsFaction(kvp.Value.OwnerId))
            {
                migrated._records[kvp.Key] = kvp.Value;
            }
        }

        foreach (int key in _noRoof)
        {
            _ = migrated._noRoof.Add(key);
        }

        foreach (KeyValuePair<int, FurnaceState> kvp in _furnaces)
        {
            if (migrated._structures.ContainsKey(kvp.Key))
            {
                migrated._furnaces[kvp.Key] = kvp.Value;
            }
        }

        foreach (KeyValuePair<int, ChestState> kvp in _chests)
        {
            if (migrated._structures.ContainsKey(kvp.Key))
            {
                migrated._chests[kvp.Key] = kvp.Value.Clone();
            }
        }

        foreach (KeyValuePair<int, DefenceRuin> kvp in _ruins)
        {
            migrated._ruins[kvp.Key] = kvp.Value;
        }

        foreach (KeyValuePair<(int Index, ulong OwnerId), DefenceMark> kvp in _marks)
        {
            migrated._marks[kvp.Key] = kvp.Value;
        }

        migrated.Revision = this.Revision + 1;
        return migrated;
    }

    internal Dictionary<int, MapTile> RawTiles => _tiles;

    internal Dictionary<int, PropDestructibility> RawPropStates => _propStates;

    internal Dictionary<int, ulong> RawPropRespawnTicks => _propRespawnTicks;

    internal Dictionary<int, TreeGrowth> RawPropStages => _propStages;

    internal Dictionary<int, MapPropKind> RawPlanted => _planted;

    internal HashSet<int> RawNoRoof => _noRoof;

    internal Dictionary<int, StructureTile> RawStructures => _structures;

    internal Dictionary<int, ConstructionSite> RawSites => _sites;

    internal Dictionary<int, StructureRecord> RawRecords => _records;

    internal Dictionary<int, FurnaceState> RawFurnaces => _furnaces;

    internal Dictionary<int, ChestState> RawChests => _chests;

    internal Dictionary<int, DefenceRuin> RawRuins => _ruins;

    internal Dictionary<(int Index, ulong OwnerId), DefenceMark> RawMarks => _marks;

    internal static ChunkDelta CreateDeserialized(int chunkX, int chunkY, ushort generatorVersion) =>
        new(chunkX, chunkY) { GeneratorVersion = generatorVersion };

    internal bool TryGetRespawnTickByIndex(int key, out ulong respawnAtTick) =>
        _propRespawnTicks.TryGetValue(key, out respawnAtTick);

    /// <summary>Serializes the delta for storage; identical bytes on every platform.</summary>
    /// <param name="currentTick">
    /// The world tick now: pending respawns are stored as the ticks left from it, so they survive a restart that resets
    /// the world tick (see <see cref="Deserialize"/>).
    /// </param>
    /// <returns>The encoded delta.</returns>
    public byte[] Serialize(ulong currentTick) => ChunkDeltaCodec.Serialize(this, currentTick);

    /// <summary>Decodes a delta written by <see cref="Serialize"/>.</summary>
    /// <param name="data">The encoded delta.</param>
    /// <param name="currentTick">The world tick now: stored respawn delays are rescheduled from it.</param>
    /// <returns>The delta, at the generator version it was recorded with.</returns>
    /// <exception cref="FormatException">
    /// The data is truncated, has an unknown or retired format (1 to 3, ADR-039) or bad tile indices.
    /// </exception>
    public static ChunkDelta Deserialize(ReadOnlySpan<byte> data, ulong currentTick) =>
        ChunkDeltaCodec.Deserialize(data, currentTick);

    /// <summary>Applies this delta onto a freshly generated chunk.</summary>
    /// <param name="chunk">The chunk, already populated from the seed.</param>
    /// <param name="tileSize">World units per tile (where planted trees stand).</param>
    public void ApplyTo(Chunk2D chunk, float tileSize)
    {
        ArgumentNullException.ThrowIfNull(chunk);

        // Planted trees first, so their prop states (growth stage) below find them.
        foreach (KeyValuePair<int, MapPropKind> kvp in _planted)
        {
            int lx = kvp.Key & Chunk2D.SizeMask;
            int ly = kvp.Key >> Chunk2D.SizeBits;
            if (chunk.FindPropIndexAt(lx, ly) < 0)
            {
                chunk.AddProp(BiomePropTables.CreatePlantedTree(kvp.Value, lx, ly, (this.ChunkX * Chunk2D.Size) + lx, (this.ChunkY * Chunk2D.Size) + ly, tileSize));
            }
        }

        foreach (KeyValuePair<int, MapTile> kvp in _tiles)
        {
            chunk.SetTile(kvp.Key & Chunk2D.SizeMask, kvp.Key >> Chunk2D.SizeBits, kvp.Value);
        }

        foreach (KeyValuePair<int, PropDestructibility> kvp in _propStates)
        {
            int index = chunk.FindPropIndexAt(kvp.Key & Chunk2D.SizeMask, kvp.Key >> Chunk2D.SizeBits);
            if (index >= 0)
            {
                chunk.SetProp(index, chunk.Props[index] with { Destructibility = kvp.Value, GrowthStage = this.GrowthStageAt(kvp.Key) });
            }
        }

        foreach (KeyValuePair<int, StructureTile> kvp in _structures)
        {
            if (!kvp.Value.IsOccupied)
            {
                continue;
            }

            int index = chunk.FindPropIndexAt(kvp.Key & Chunk2D.SizeMask, kvp.Key >> Chunk2D.SizeBits);
            if (index >= 0 && chunk.Props[index].Destructibility.IsDestructible && !chunk.Props[index].Destructibility.IsDestroyed)
            {
                chunk.SetProp(index, chunk.Props[index] with { Destructibility = chunk.Props[index].Destructibility.ApplyDamage(float.MaxValue) });
            }
        }
    }
}
