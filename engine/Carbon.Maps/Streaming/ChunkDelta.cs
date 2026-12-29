// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming.Changes;

namespace Carbon.Maps.Streaming;

/// <summary>
/// Player-made changes to one chunk on top of its deterministic, seed-generated baseline.
/// A chunk is regenerated from the seed whenever it is (re)loaded, and its delta is then re-applied,
/// so edits survive eviction. Deltas are also the unit persisted to storage and sent over the wire.
/// </summary>
public sealed class ChunkDelta
{
    private readonly ChunkRevision _revision = new();

    /// <summary>Initializes a new instance of the <see cref="ChunkDelta"/> class.</summary>
    /// <param name="chunkX">Chunk X coordinate.</param>
    /// <param name="chunkY">Chunk Y coordinate.</param>
    public ChunkDelta(int chunkX, int chunkY)
    {
        this.ChunkX = chunkX;
        this.ChunkY = chunkY;
        this.Contents = new ChunkContents();
        this.Battle = new BattleTraces();
        this.Props = new PropChanges(_revision);
        this.Buildings = new BuildingChanges(_revision, this.Contents);
    }

    /// <summary>Gets the chunk X coordinate.</summary>
    public int ChunkX { get; }

    /// <summary>Gets the chunk Y coordinate.</summary>
    public int ChunkY { get; }

    /// <summary>Gets the packed chunk key.</summary>
    public long Key => Chunk2D.PackKey(this.ChunkX, this.ChunkY);

    /// <summary>
    /// Gets a monotonically increasing revision, bumped on every change that is sent. Clients compare it to decide
    /// whether their cached copy of the chunk is stale.
    /// </summary>
    public uint Revision => _revision.Value;

    /// <summary>
    /// Gets the generator version the delta was recorded against. Edits only line up with the world they were
    /// made in: a delta of another version is not applied (<see cref="ChunkWorld2D.ImportDelta"/>).
    /// </summary>
    public ushort GeneratorVersion { get; private set; } = ProceduralWorldGenerator.GeneratorVersion;

    /// <summary>Gets what happened to the props. Sent, and raises <see cref="Revision"/>.</summary>
    public PropChanges Props { get; }

    /// <summary>Gets what players built. Sent, and raises <see cref="Revision"/>.</summary>
    public BuildingChanges Buildings { get; }

    /// <summary>Gets what the things standing here hold. Stays on the server and raises nothing.</summary>
    public ChunkContents Contents { get; }

    /// <summary>Gets what battles left behind. Stays on the server and raises nothing.</summary>
    public BattleTraces Battle { get; }

    /// <summary>Gets a value indicating whether the delta holds no changes.</summary>
    public bool IsEmpty => this.Props.IsEmpty && this.Buildings.IsEmpty && this.Contents.IsEmpty && this.Battle.IsEmpty;

    /// <summary>Converts local tile coordinates into the delta's local index.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <returns>The local index.</returns>
    public static int ToLocalIndex(int localX, int localY) => (localY * Chunk2D.Size) + localX;

    // The tiles of what a chunk keeps at a local index: a site or a ruin, anchored there in world tiles.
    internal static Footprint FootprintAt(int chunkX, int chunkY, int localIndex, int width, int height) =>
        new((chunkX * Chunk2D.Size) + (localIndex % Chunk2D.Size), (chunkY * Chunk2D.Size) + (localIndex / Chunk2D.Size), width, height);

    /// <summary>Gets or sets the place <see cref="ChunkDeltaStore"/> keeps this delta at.</summary>
    internal int Slot { get; set; }

    /// <summary>Gets or sets the place of this delta in <see cref="ChunkDeltaStore.All"/>.</summary>
    internal int Order { get; set; }

    /// <summary>Overrides the revision, used when importing a persisted or received delta.</summary>
    /// <param name="revision">The stored revision.</param>
    public void RestoreRevision(uint revision) => _revision.Restore(revision);

    internal static ChunkDelta CreateDeserialized(int chunkX, int chunkY, ushort generatorVersion) =>
        new(chunkX, chunkY) { GeneratorVersion = generatorVersion };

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
    /// <param name="structures">The structures of the world that loads the delta.</param>
    /// <returns>The delta, at the generator version it was recorded with.</returns>
    /// <exception cref="FormatException">
    /// The data is truncated, has an unknown or retired format (ADR-119) or bad tile indices.
    /// </exception>
    public static ChunkDelta Deserialize(ReadOnlySpan<byte> data, ulong currentTick, StructureCatalog structures) =>
        ChunkDeltaCodec.Deserialize(data, currentTick, structures);

    /// <summary>Applies this delta onto a freshly generated chunk.</summary>
    /// <param name="chunk">The chunk, already populated from the seed.</param>
    /// <param name="tileSize">World units per tile (where planted trees stand).</param>
    public void ApplyTo(Chunk2D chunk, float tileSize)
    {
        ArgumentNullException.ThrowIfNull(chunk);

        this.Props.ApplyTo(chunk, tileSize);
        this.Buildings.ApplyTo(chunk);
    }
}
