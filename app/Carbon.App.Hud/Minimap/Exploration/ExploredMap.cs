// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Minimap.Markers;
using Carbon.App.VectorArt;
using Carbon.Maps.Streaming;

namespace Carbon.App.Hud.Minimap.Exploration;

/// <summary>
/// The explored map of the bound world and character: it binds a world and joins its <see cref="Chunks"/>, its
/// <see cref="Pins"/> and its <see cref="Way"/> with the file they are kept in, a compact Deflate-compressed
/// <c>.cmap</c> (AOT-safe, no reflection).
/// </summary>
public sealed class ExploredMap
{
    private readonly ExploredMapWorker _worker = new();
    private readonly MapChanges _changes = new();
    private readonly string? _directory;

    // The bound map. A journey hands it to the worker, which owns it from then on.
    private ExploredMapData _map = new();

    private Task<ExploredMapData>? _loading;

    private ulong _boundSeed;
    private string _boundWorldId = "overworld";
    private string _boundCharacter = string.Empty;
    private bool _isBound;

    /// <summary>Initializes a new instance of the <see cref="ExploredMap"/> class.</summary>
    /// <param name="storageDirectory">The folder of the maps; <see cref="string.Empty"/> stores nothing.</param>
    public ExploredMap(string storageDirectory)
    {
        ArgumentNullException.ThrowIfNull(storageDirectory);
        _directory = storageDirectory;
        this.Chunks = new ExploredChunks(_changes);
        this.Pins = new MapPins(_changes);
        this.Pins.Attach(_map);
        this.Way = new WayMarker(this.Pins, _changes);
        this.Way.Attach(_map);
    }

    /// <summary>
    /// Gets or sets where the world is played: the server's address and port, or the single-player world (ADR-116). It
    /// is part of the file name, so set it before the first <see cref="BindWorld"/>.
    /// </summary>
    public string Place { get; set; } = string.Empty;

    /// <summary>Gets the seed of the bound world; 0 before one is bound.</summary>
    internal ulong WorldSeed => _boundSeed;

    /// <summary>Gets the explored ground of the bound map.</summary>
    internal ExploredChunks Chunks { get; }

    /// <summary>Gets the pins of the bound map.</summary>
    internal MapPins Pins { get; }

    /// <summary>Gets where the player is being led.</summary>
    internal WayMarker Way { get; }

    /// <inheritdoc cref="MapChanges.Revision"/>
    public int Revision => _changes.Revision;

    /// <summary>Gets the lock the file is written under (tests hold it to change the map while a save is in flight).</summary>
    internal Lock FileWriteGate => _worker.Gate;

    /// <summary>Gets the last background save, if one was started.</summary>
    internal Task? PendingSave => _worker.PendingSave;

    /// <summary>Gets the read of the bound map while it has not arrived.</summary>
    internal Task? PendingLoad => _loading;

    /// <summary>
    /// Binds the map to <paramref name="worldSeed"/>, <paramref name="characterName"/>, and <paramref name="worldId"/>.
    /// The map left behind is written and the saved map of the new world is read on a worker; it appears once read, and
    /// what was seen meanwhile stays.
    /// </summary>
    public void BindWorld(ulong worldSeed, string? characterName, string? worldId = null)
    {
        string normalizedChar = string.IsNullOrWhiteSpace(characterName) ? "default" : characterName.Trim();
        string normalizedWorld = string.IsNullOrWhiteSpace(worldId) ? "overworld" : worldId.Trim();
        this.TakeLoadedMap(wait: false);
        if (_isBound
            && _boundSeed == worldSeed
            && string.Equals(_boundWorldId, normalizedWorld, StringComparison.OrdinalIgnoreCase)
            && string.Equals(_boundCharacter, normalizedChar, StringComparison.Ordinal))
        {
            return;
        }

        this.LeaveMap();
        if (_isBound && !string.Equals(_boundCharacter, normalizedChar, StringComparison.Ordinal))
        {
            this.Way.DropTrail();
        }

        _boundSeed = worldSeed;
        _boundWorldId = normalizedWorld;
        this.Way.Enter(normalizedWorld);
        _boundCharacter = normalizedChar;
        _isBound = true;
        if (this.ResolveSavePath() is { } path)
        {
            _loading = _worker.ReadAsync(path, worldSeed);
        }

        this.Chunks.Start(_map, savedComing: _loading is not null);
        _changes.Redraw();
    }

    // Hands the bound map to the worker to be written and starts an empty one.
    private void LeaveMap()
    {
        if (_isBound && _changes.IsUnsaved && this.ResolveSavePath() is { } path)
        {
            _worker.WriteLeft(_map, _loading, _boundSeed, path);
        }

        _map = new ExploredMapData();
        this.Pins.Attach(_map);
        this.Way.Attach(_map);
        _loading = null;
        _changes.Settle();
    }

    /// <summary>Takes the saved map of the bound world once the worker has read it, waiting for it when <paramref name="wait"/>.</summary>
    internal void TakeLoadedMap(bool wait)
    {
        if (_loading is not { } loading || (!wait && !loading.IsCompleted))
        {
            return;
        }

        this.Adopt(loading.GetAwaiter().GetResult());
    }

    // Its own method so the closure is made only when a map has arrived: BindWorld runs every frame.
    private void Adopt(ExploredMapData saved)
    {
        saved.Absorb(_map);
        _map = saved;
        _loading = null;
        this.Chunks.Adopt(saved);
        this.Pins.Attach(saved);
        this.Way.Attach(saved);
        _changes.Redraw();
    }

    /// <summary>
    /// Saves what is due and records the ground within <paramref name="exploreRadiusChunks"/> of the player.
    /// </summary>
    public void RecordAroundPlayer(
        ChunkWorld2D world,
        IVectorArtLibrary? art,
        Vector2 playerWorldPos,
        float dt,
        int exploreRadiusChunks = ExploredChunks.DefaultExploreRadiusChunks,
        int maxChunksToBake = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxChunksToBake, 1);

        this.TakeLoadedMap(wait: false);
        if (_changes.SaveDue(dt))
        {
            this.TrySave(force: false);
        }

        this.Chunks.Record(world, art, playerWorldPos, exploreRadiusChunks, maxChunksToBake);
        if (MotherlodeSightings.Look(world, playerWorldPos, this.Chunks))
        {
            _changes.Explored();
        }
    }

    /// <summary>Marks the lair of a keeper the player sees among <paramref name="entities"/>.</summary>
    public void SightKeeper(IReadOnlyList<RemoteEntityView> entities, float tileSize)
    {
        ArgumentNullException.ThrowIfNull(entities);
        if (KeeperSightings.Look(entities, tileSize, this.Chunks))
        {
            _changes.Explored();
        }
    }

    /// <summary>
    /// Persists pending exploration/pin changes when disk storage is enabled. Non-forced saves compress and flush on the
    /// worker so frame updates/renders never stall; a forced save (shutdown) returns once everything is on disk, also
    /// the maps left behind on journeys.
    /// </summary>
    public void TrySave(bool force = false)
    {
        if (force)
        {
            this.TakeLoadedMap(wait: true);
            _worker.Drain();
        }

        // Before the saved map arrives there is only a part of it, which must not replace the file.
        if (!_isBound || !_changes.IsUnsaved || _loading is not null)
        {
            return;
        }

        string? filePath = this.ResolveSavePath();
        if (filePath is null)
        {
            _changes.Settle();
            return;
        }

        if (!force && _worker.IsSaving)
        {
            return;
        }

        _worker.Save(_map, _boundSeed, filePath);
        _changes.Settle();
        if (force)
        {
            _worker.Drain();
        }
    }

    private string? ResolveSavePath() => _directory is { Length: > 0 } folder
        ? Path.Combine(folder, ExploredMapFileName.Of(_boundWorldId, _boundSeed, _boundCharacter, this.Place))
        : null;
}
