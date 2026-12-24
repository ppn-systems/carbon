// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.VectorArt;
using Carbon.Maps.Biomes;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Streaming;
using Carbon.Desktop.Hud.Minimap.Pins;

namespace Carbon.Desktop.Hud.Minimap;

/// <summary>
/// Persistent per-world, per-character exploration archive storing every visited chunk's baked terrain snapshot,
/// discovered permanent landmarks, last death marker, and player-named waypoint pins.
/// Saved locally as a compact Deflate-compressed binary <c>.cmap</c> file (AOT-safe, no reflection).
/// </summary>
public sealed class ExploredMapArchive
{
    /// <summary>Maximum number of custom pins saved per world/character.</summary>
    public const int MaxPins = 24;

    /// <summary>Default chunk radius recorded around the player as explored.</summary>
    public const int DefaultExploreRadiusChunks = 3;

    private const float AutoSaveIntervalSeconds = 8f;

    private readonly HashSet<long> _dirtyChunks = new();
    private readonly Lock _fileWriteGate = new();
    private readonly string? _directory;

    // What one autosave writes, taken on the frame and read by the worker; reused, so only one autosave runs at a time.
    private readonly ExploredMapSnapshot _autoSave = new();

    // The bound map. A journey hands it to the worker, which owns it from then on.
    private ExploredMapData _map = new();

    // Every read and write of a map runs on the worker in the order asked, so a map read again holds what was written.
    private Task _io = Task.CompletedTask;
    private Task<ExploredMapData>? _loading;

    private ulong _boundSeed;
    private string _boundWorldId = "overworld";
    private string _boundCharacter = string.Empty;
    private bool _isBound;
    private bool _dirty;
    private bool _pinDirty;
    private float _saveCooldown;
    private int _lastCaptureChunkX = int.MinValue;
    private int _lastCaptureChunkY = int.MinValue;
    private Task? _pendingSaveTask;

    /// <summary>Initializes a new instance of the <see cref="ExploredMapArchive"/> class.</summary>
    /// <param name="storageDirectory">
    /// Optional storage folder; pass <see langword="null"/> for default <c>%LOCALAPPDATA%/Carbon/maps</c>, or
    /// <see cref="string.Empty"/> for in-memory only (tests).
    /// </param>
    public ExploredMapArchive(string? storageDirectory = null)
    {
        // Resolved once, here: asking the system for the folder on a journey would read the disk on the frame.
        _directory = storageDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "Carbon", "maps");
    }

    /// <summary>
    /// Gets or sets where the world is played: the server's address and port, or the single-player world (ADR-116). It
    /// is part of the file name, so set it before the first <see cref="BindWorld"/>.
    /// </summary>
    public string Place { get; set; } = string.Empty;

    /// <summary>Gets the number of explored chunks currently stored.</summary>
    public int ExploredChunkCount => _map.Chunks.Count;

    /// <summary>Gets all permanently discovered landmarks.</summary>
    public IReadOnlyList<MapLandmark> DiscoveredPois => _map.PoisReadOnly;

    /// <summary>Gets all player-placed pins (read-only view; mutate via archive methods).</summary>
    public ReadOnlyCollection<MapPinEntry> Pins => _map.PinsReadOnly;

    /// <summary>Monotonically increasing counter bumped whenever <see cref="BindWorld"/> switches world or character.</summary>
    public int BindVersion { get; private set; }

    /// <summary>Gets the active pin ID currently guiding the player, or <c>0</c> when none.</summary>
    public long ActivePinId => _map.ActivePinId;

    /// <summary>Gets the most recent recorded player death tile, if any.</summary>
    public (float TileX, float TileY)? LastDeathTile => _map.LastDeathTile;

    /// <summary>Gets the way back to dropped gold while it lasts, else <see langword="null"/>.</summary>
    public DeathLootTrail? LootTrail { get; private set; }

    /// <summary>The distance at which dropped gold counts as reached (ADR-122 D2).</summary>
    public const float LootArrivalRadiusTiles = 3f;

    /// <summary>Points at dropped gold, over any tracked pin, which stays tracked underneath.</summary>
    public void TrackLoot(DeathLootTrail trail)
    {
        ArgumentNullException.ThrowIfNull(trail);
        this.LootTrail = trail;
        this.Revision++;
    }

    /// <summary>Gets whether the death marker itself is the active navigation target.</summary>
    public bool IsTrackingDeath => _map.TrackDeath && _map.LastDeathTile.HasValue;

    /// <summary>Monotonically increasing revision bumped whenever any chunk snapshot or pin changes.</summary>
    public int Revision { get; private set; }

    /// <summary>Gets the lock the file is written under (tests hold it to change the map while a save is in flight).</summary>
    internal Lock FileWriteGate => _fileWriteGate;

    /// <summary>Gets the last background save, if one was started.</summary>
    internal Task? PendingSave => _pendingSaveTask;

    /// <summary>Gets the read of the bound map while it has not arrived.</summary>
    internal Task? PendingLoad => _loading;

    /// <summary>Attempts to read an explored chunk snapshot by chunk coordinates.</summary>
    internal bool TryGetChunkSnapshot(int chunkX, int chunkY, out ExploredChunkSnapshot? snapshot) =>
        _map.Chunks.TryGetValue(Chunk2D.PackKey(chunkX, chunkY), out snapshot);

    /// <summary>
    /// Binds the archive to <paramref name="worldSeed"/>, <paramref name="characterName"/>, and <paramref name="worldId"/>.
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
            this.LootTrail = null;
        }

        _boundSeed = worldSeed;
        _boundWorldId = normalizedWorld;
        _boundCharacter = normalizedChar;
        _isBound = true;
        if (this.ResolveSavePath() is { } path)
        {
            _loading = this.QueueAsync(() => ExploredMapData.Read(path, worldSeed));
        }

        this.BindVersion++;
        this.Revision++;
    }

    // Hands the bound map to the worker to be written and starts an empty one.
    private void LeaveMap()
    {
        ExploredMapData left = _map;
        Task<ExploredMapData>? unread = _loading;
        if (_isBound && _dirty && this.ResolveSavePath() is { } path)
        {
            ulong seed = _boundSeed;
            _ = this.QueueAsync(() =>
            {
                // Left before the saved map arrived: what was seen meanwhile goes on top of it.
                ExploredMapData whole = left;
                if (unread is not null)
                {
                    whole = unread.Result;
                    whole.Absorb(left);
                }

                ExploredMapSnapshot snapshot = new();
                snapshot.Take(whole, seed);
                return snapshot.Write(path);
            });
        }

        _map = new ExploredMapData();
        _loading = null;
        _dirtyChunks.Clear();
        _dirty = false;
        _pinDirty = false;
        _saveCooldown = AutoSaveIntervalSeconds;
        _lastCaptureChunkX = int.MinValue;
        _lastCaptureChunkY = int.MinValue;
    }

    /// <summary>Takes the saved map of the bound world once the worker has read it, waiting for it when <paramref name="wait"/>.</summary>
    internal void TakeLoadedMap(bool wait)
    {
        if (_loading is not { } loading || (!wait && !loading.IsCompleted))
        {
            return;
        }

        ExploredMapData saved = loading.GetAwaiter().GetResult();
        saved.Absorb(_map);
        _map = saved;
        _loading = null;
        _ = _dirtyChunks.RemoveWhere(key => !saved.Chunks.ContainsKey(key));
        this.Revision++;
    }

    private Task<T> QueueAsync<T>(Func<T> job)
    {
        Task<T> next = _io.ContinueWith(
            _ =>
            {
                lock (_fileWriteGate)
                {
                    return job();
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.None,
            TaskScheduler.Default);
        _io = next;
        return next;
    }

    /// <summary>Marks an explored chunk as needing re-capture (e.g. a structure was built or demolished).</summary>
    public void InvalidateChunk(int chunkX, int chunkY)
    {
        long key = Chunk2D.PackKey(chunkX, chunkY);
        // While the saved map is still being read, every chunk may be in it.
        if (_loading is not null || _map.Chunks.ContainsKey(key))
        {
            _ = _dirtyChunks.Add(key);
        }
    }

    /// <summary>
    /// Captures loaded terrain chunks within <paramref name="exploreRadiusChunks"/> of the player (steady-state calls
    /// inside already-explored chunks perform zero allocations).
    /// </summary>
    public void RecordAroundPlayer(
        ChunkWorld2D world,
        IVectorArtLibrary? art,
        Vector2 playerWorldPos,
        float dt,
        int exploreRadiusChunks = DefaultExploreRadiusChunks,
        int maxChunksToBake = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxChunksToBake, 1);

        this.TakeLoadedMap(wait: false);

        if (_dirty)
        {
            _saveCooldown -= MathF.Max(0f, dt);
            if (_pinDirty || _saveCooldown <= 0f)
            {
                this.TrySave(force: false);
            }
        }

        float tileSize = MathF.Max(1f, world.TileSize);
        int centerCx = Chunk2D.ToChunkCoord((int)MathF.Floor(playerWorldPos.X / tileSize));
        int centerCy = Chunk2D.ToChunkCoord((int)MathF.Floor(playerWorldPos.Y / tileSize));

        if (centerCx == _lastCaptureChunkX && centerCy == _lastCaptureChunkY && _dirtyChunks.Count == 0)
        {
            return;
        }

        bool capturedAny = false;
        bool allCompleted = true;
        int bakedThisCall = 0;
        for (int cy = centerCy - exploreRadiusChunks; cy <= centerCy + exploreRadiusChunks; cy++)
        {
            for (int cx = centerCx - exploreRadiusChunks; cx <= centerCx + exploreRadiusChunks; cx++)
            {
                long key = Chunk2D.PackKey(cx, cy);
                bool needRebake = _dirtyChunks.Contains(key);
                if (_map.Chunks.TryGetValue(key, out ExploredChunkSnapshot? existing) && !needRebake)
                {
                    continue;
                }

                if (bakedThisCall >= maxChunksToBake)
                {
                    allCompleted = false;
                    continue;
                }

                // A bake reads the neighbours' edge tiles, and the outer ring streams in over several frames.
                if (!world.TryGetChunk(cx, cy, out Chunk2D? chunk) || chunk is null || !HasNeighbours(world, cx, cy))
                {
                    allCompleted = false;
                    continue;
                }

                if (needRebake)
                {
                    _ = _dirtyChunks.Remove(key);
                }

                byte[] pixels = new byte[ExploredChunkSnapshot.PixelByteCount];
                byte[] biomes = new byte[ExploredChunkSnapshot.BiomeByteCount];
                MinimapPalette.BakeChunk(chunk, world, art, pixels, biomes);
                _map.Chunks[key] = new ExploredChunkSnapshot(cx, cy, pixels, biomes) { BakeVersion = (existing?.BakeVersion ?? 0) + 1 };

                this.RecordChunkPois(chunk, world);
                capturedAny = true;
                bakedThisCall++;
            }
        }

        if (allCompleted && _dirtyChunks.Count == 0)
        {
            _lastCaptureChunkX = centerCx;
            _lastCaptureChunkY = centerCy;
        }

        if (capturedAny)
        {
            _dirty = true;
            this.Revision++;
        }
    }

    private static bool HasNeighbours(ChunkWorld2D world, int chunkX, int chunkY) =>
        world.TryGetChunk(chunkX - 1, chunkY, out _) && world.TryGetChunk(chunkX + 1, chunkY, out _) &&
        world.TryGetChunk(chunkX, chunkY - 1, out _) && world.TryGetChunk(chunkX, chunkY + 1, out _);

    /// <summary>Returns the biome of an already-explored tile, if available.</summary>
    public bool TryGetExploredBiome(int tileX, int tileY, out BiomeKind biome)
    {
        int cx = Chunk2D.ToChunkCoord(tileX);
        int cy = Chunk2D.ToChunkCoord(tileY);
        if (_map.Chunks.TryGetValue(Chunk2D.PackKey(cx, cy), out ExploredChunkSnapshot? snap))
        {
            int lx = Chunk2D.ToLocalCoord(tileX);
            int ly = Chunk2D.ToLocalCoord(tileY);
            biome = (BiomeKind)snap.Biomes[(ly * Chunk2D.Size) + lx];
            return true;
        }

        biome = default;
        return false;
    }

    /// <summary>Returns whether chunk <c>(chunkX, chunkY)</c> has been explored.</summary>
    internal bool IsChunkExplored(int chunkX, int chunkY) => _map.Chunks.ContainsKey(Chunk2D.PackKey(chunkX, chunkY));

    /// <summary>Adds a new custom pin, enforcing <see cref="MaxPins"/> (returns <see langword="null"/> when full).</summary>
    public MapPinEntry? AddPin(float tileX, float tileY, MapPinIconKind icon, string? name, bool activateNavigation = true)
    {
        if (_map.Pins.Count >= MaxPins)
        {
            return null;
        }

        string resolvedName = SanitizePinName(name);
        if (string.IsNullOrEmpty(resolvedName))
        {
            resolvedName = DefaultPinLabel(icon, _map.Pins.Count + 1);
        }

        MapPinEntry entry = new(_map.NextPinId++, tileX, tileY, icon, resolvedName);
        _map.Pins.Add(entry);
        if (activateNavigation)
        {
            _map.ActivePinId = entry.Id;
            _map.TrackDeath = false;
            _map.NavigationChosen = true;
        }

        this.MarkPinsChanged();
        return entry;
    }

    /// <summary>Finds a pin matching <paramref name="id"/>.</summary>
    public MapPinEntry? FindPin(long id)
    {
        for (int i = 0; i < _map.Pins.Count; i++)
        {
            if (_map.Pins[i].Id == id)
            {
                return _map.Pins[i];
            }
        }

        return null;
    }

    /// <summary>Deletes pin <paramref name="id"/> (clears active route if it pointed here).</summary>
    public bool RemovePin(long id)
    {
        for (int i = 0; i < _map.Pins.Count; i++)
        {
            if (_map.Pins[i].Id == id)
            {
                _map.Pins.RemoveAt(i);
                if (_map.ActivePinId == id)
                {
                    _map.ActivePinId = 0;
                }

                this.MarkPinsChanged();
                return true;
            }
        }

        return false;
    }

    /// <summary>Renames an existing pin.</summary>
    public bool RenamePin(long id, string? newName)
    {
        MapPinEntry? pin = this.FindPin(id);
        if (pin is null)
        {
            return false;
        }

        string sanitized = SanitizePinName(newName);
        if (string.IsNullOrEmpty(sanitized))
        {
            sanitized = DefaultPinLabel(pin.Icon, 1);
        }

        if (string.Equals(pin.Name, sanitized, StringComparison.Ordinal))
        {
            return true;
        }

        pin.Name = sanitized;
        this.MarkPinsChanged();
        return true;
    }

    /// <summary>Updates the icon of an existing pin.</summary>
    public bool SetPinIcon(long id, MapPinIconKind icon)
    {
        MapPinEntry? pin = this.FindPin(id);
        if (pin is null)
        {
            return false;
        }

        if (pin.Icon == icon)
        {
            return true;
        }

        pin.Icon = icon;
        this.MarkPinsChanged();
        return true;
    }

    /// <summary>Activates navigation arrow tracking for pin <paramref name="id"/> (or stops when <c>0</c>).</summary>
    public void SetActivePin(long id)
    {
        if (id != 0 && this.FindPin(id) is null)
        {
            return;
        }

        this.LootTrail = null;
        _map.ActivePinId = id;
        if (id != 0)
        {
            _map.TrackDeath = false;
        }

        _map.NavigationChosen = true;
        this.MarkPinsChanged();
    }

    /// <summary>Records the local player's most recent death location.</summary>
    public void RecordDeathMarker(Vector2 worldPos, float tileSize)
    {
        float safeTile = MathF.Max(1f, tileSize);
        float tx = worldPos.X / safeTile;
        float ty = worldPos.Y / safeTile;
        if (_map.LastDeathTile is (float ox, float oy) && MathF.Abs(ox - tx) < 0.25f && MathF.Abs(oy - ty) < 0.25f)
        {
            return;
        }

        _map.LastDeathTile = (tx, ty);
        this.MarkPinsChanged();
    }

    /// <summary>Toggles navigation tracking toward the recorded death location.</summary>
    public void SetTrackDeathMarker(bool enabled)
    {
        if (enabled && !_map.LastDeathTile.HasValue)
        {
            return;
        }

        this.LootTrail = null;
        _map.TrackDeath = enabled;
        if (enabled)
        {
            _map.ActivePinId = 0;
        }

        _map.NavigationChosen = true;
        this.MarkPinsChanged();
    }

    /// <summary>Clears the recorded death marker.</summary>
    public void ClearDeathMarker()
    {
        this.LootTrail = null;
        if (!_map.LastDeathTile.HasValue && !_map.TrackDeath)
        {
            return;
        }

        _map.LastDeathTile = null;
        _map.TrackDeath = false;
        _map.NavigationChosen = true;
        this.MarkPinsChanged();
    }

    /// <summary>Stops active navigation without deleting the underlying pin.</summary>
    public void ClearActiveNavigation()
    {
        if (this.LootTrail is not null)
        {
            this.LootTrail = null;
            this.Revision++;
            return;
        }

        if (_map.ActivePinId == 0 && !_map.TrackDeath)
        {
            return;
        }

        _map.ActivePinId = 0;
        _map.TrackDeath = false;
        _map.NavigationChosen = true;
        this.MarkPinsChanged();
    }

    /// <summary>Resolves the active navigation target if a pin or death marker is currently tracked.</summary>
    public bool TryGetActiveTarget(out MapNavigationTarget target)
    {
        if (this.LootTrail is { } trail && trail.Loot.SecondsLeft is int left and > 0)
        {
            bool here = string.Equals(trail.WorldId, _boundWorldId, StringComparison.OrdinalIgnoreCase);
            target = new MapNavigationTarget(trail.TileX, trail.TileY, MapPinIconKind.Danger, GameText.Get("world_map.death_marker"), IsDeathMarker: true, left, here ? null : trail.WorldId);
            return true;
        }

        if (_map.ActivePinId != 0 && this.FindPin(_map.ActivePinId) is { } pin)
        {
            target = new MapNavigationTarget(pin.TileX, pin.TileY, pin.Icon, pin.Name, IsDeathMarker: false);
            return true;
        }

        if (_map.TrackDeath && _map.LastDeathTile is (float dx, float dy))
        {
            target = new MapNavigationTarget(dx, dy, MapPinIconKind.Danger, GameText.Get("world_map.death_marker"), IsDeathMarker: true);
            return true;
        }

        target = default;
        return false;
    }

    /// <summary>Checks whether the player arrived within <paramref name="arrivalRadiusTiles"/> of the active target and clears tracking.</summary>
    public bool CheckArrival(Vector2 playerWorldPos, float tileSize, float arrivalRadiusTiles, out string arrivedLabel)
    {
        if (this.LootTrail is { Loot.SecondsLeft: 0 } expired)
        {
            this.EndLootTrail(expired);
        }

        if (!this.TryGetActiveTarget(out MapNavigationTarget target))
        {
            arrivedLabel = string.Empty;
            return false;
        }

        float safeTile = MathF.Max(1f, tileSize);
        float px = playerWorldPos.X / safeTile;
        float py = playerWorldPos.Y / safeTile;
        float dx = target.TileX - px;
        float dy = target.TileY - py;
        DeathLootTrail? trail = target.SecondsLeft > 0 ? this.LootTrail : null;
        float radius = trail is null ? arrivalRadiusTiles : LootArrivalRadiusTiles;
        if (target.OtherWorldId is null && (dx * dx) + (dy * dy) <= radius * radius)
        {
            arrivedLabel = target.Label;
            if (trail is not null)
            {
                this.EndLootTrail(trail);
            }
            else if (target.IsDeathMarker)
            {
                this.ClearDeathMarker();
            }
            else
            {
                this.ClearActiveNavigation();
            }

            return true;
        }

        arrivedLabel = string.Empty;
        return false;
    }

    // Ends the trail and takes its mark off the map of the death's world; the tracked pin shows again.
    private void EndLootTrail(DeathLootTrail trail)
    {
        this.LootTrail = null;
        if (string.Equals(trail.WorldId, _boundWorldId, StringComparison.OrdinalIgnoreCase))
        {
            _map.LastDeathTile = null;
            _map.TrackDeath = false;
            this.MarkPinsChanged();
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
            _io.GetAwaiter().GetResult();
        }

        // Before the saved map arrives there is only a part of it, which must not replace the file.
        if (!_isBound || !_dirty || _loading is not null)
        {
            return;
        }

        string? filePath = this.ResolveSavePath();
        if (filePath is null)
        {
            _dirty = false;
            _pinDirty = false;
            return;
        }

        if (!force && _pendingSaveTask is { IsCompleted: false })
        {
            return;
        }

        _autoSave.Take(_map, _boundSeed);
        _dirty = false;
        _pinDirty = false;
        _saveCooldown = AutoSaveIntervalSeconds;

        _pendingSaveTask = this.QueueAsync(() => _autoSave.Write(filePath));
        if (force)
        {
            _pendingSaveTask.GetAwaiter().GetResult();
        }
    }

    private void RecordChunkPois(Chunk2D chunk, ChunkWorld2D world)
    {
        for (int i = 0; i < chunk.PointsOfInterest.Count; i++)
        {
            PointOfInterest poi = chunk.PointsOfInterest[i];
            if (Chunk2D.ToChunkCoord(poi.TileX) != chunk.ChunkX || Chunk2D.ToChunkCoord(poi.TileY) != chunk.ChunkY)
            {
                continue;
            }

            MapLandmarkKind landmarkKind = MapLandmarkMapper.FromPointOfInterest(poi.Type);
            if (!IsPersistentLandmark(landmarkKind))
            {
                continue;
            }

            _map.AddPoi(poi.TileX, poi.TileY, landmarkKind);
        }

        MapLandmarkKind caveKind = MapLandmarkMapper.FromCavePortal(world.Generator.CavePortalKind);
        if (caveKind != MapLandmarkKind.None && world.Generator.Caves is { } caves)
        {
            (int cellX, int cellY) = CaveEntranceResolver.CellOfChunk(chunk.ChunkX, chunk.ChunkY);
            CaveEntranceSite site = caves.GetCell(cellX, cellY);
            if (site.Exists && Chunk2D.ToChunkCoord(site.TileX) == chunk.ChunkX && Chunk2D.ToChunkCoord(site.TileY) == chunk.ChunkY)
            {
                _map.AddPoi(site.TileX, site.TileY, caveKind);
            }
        }
    }

    internal static bool IsPersistentLandmark(MapLandmarkKind type) =>
        type is MapLandmarkKind.RiverVillage
            or MapLandmarkKind.DesertVillage
            or MapLandmarkKind.SnowVillage
            or MapLandmarkKind.SwampVillage
            or MapLandmarkKind.MountainShrine
            or MapLandmarkKind.CaveEntrance
            or MapLandmarkKind.CaveExit;

    private void MarkPinsChanged()
    {
        _dirty = true;
        _pinDirty = true;
        _saveCooldown = 0f;
        this.Revision++;
    }

    private string? ResolveSavePath()
    {
        if (_directory is not { Length: > 0 } baseDir)
        {
            return null;
        }

        string safeWorld = SanitizeFileName(_boundWorldId);
        string safeChar = SanitizeFileName(_boundCharacter);
        // The generator version is part of the name: a new generator lays out a different world, so a map explored in the
        // old one must not be drawn over it.
        string fileName = $"{safeWorld}_{_boundSeed.ToString("x16", CultureInfo.InvariantCulture)}_g{ProceduralWorldGenerator.GeneratorVersion}_{safeChar}{(this.Place.Length == 0 ? string.Empty : "@" + EncodePlace(this.Place))}.cmap";
        return Path.Combine(baseDir, fileName);
    }

    private static string SanitizeFileName(string value)
    {
        Span<char> buf = stackalloc char[Math.Min(value.Length, 32)];
        int written = 0;
        for (int i = 0; i < value.Length && written < buf.Length; i++)
        {
            char c = value[i];
            buf[written++] = char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_';
        }

        return written == 0 ? "default" : new string(buf[..written]);
    }

    // Lower-case letters, digits and '-' stay; every other byte is written _xx. So two places never share a name, also
    // where the file system ignores case. A name too long for a file keeps its start and a hash of the whole.
    private static string EncodePlace(string place)
    {
        const int maxLength = 96;
        byte[] bytes = Encoding.UTF8.GetBytes(place);
        StringBuilder name = new(bytes.Length);
        foreach (byte b in bytes)
        {
            char c = (char)b;
            if (char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-')
            {
                _ = name.Append(c);
            }
            else
            {
                _ = name.Append(CultureInfo.InvariantCulture, $"_{b:x2}");
            }
        }

        return name.Length <= maxLength
            ? name.ToString()
            : $"{name.ToString(0, 64)}_{Convert.ToHexStringLower(SHA256.HashData(bytes).AsSpan(0, 16))}";
    }

    internal static string SanitizePinName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        string trimmed = name.Trim();
        return trimmed.Length <= 24 ? trimmed : trimmed[..24];
    }

    internal static string DefaultPinLabel(MapPinIconKind icon, int index)
    {
        string prefix = icon switch
        {
            MapPinIconKind.Home => GameText.Get("world_map.pin_default.home"),
            MapPinIconKind.Danger => GameText.Get("world_map.pin_default.danger"),
            MapPinIconKind.Treasure => GameText.Get("world_map.pin_default.treasure"),
            MapPinIconKind.Star => GameText.Get("world_map.pin_default.star"),
            MapPinIconKind.Target or _ => GameText.Get("world_map.pin_default.target"),
        };
        return string.Create(CultureInfo.InvariantCulture, $"{prefix} #{index}");
    }
}
