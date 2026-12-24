// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.IO.Compression;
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

    private const uint FileMagic = 0x50414D43; // 'C','M','A','P'
    private const int FileVersion = 1;
    private const float AutoSaveIntervalSeconds = 8f;

    private readonly Dictionary<long, ExploredChunkSnapshot> _chunks = new();
    private readonly HashSet<long> _dirtyChunks = new();
    private readonly HashSet<long> _discoveredPoiKeys = new();
    private readonly List<MapLandmark> _pois = new();
    private readonly ReadOnlyCollection<MapLandmark> _poisReadOnly;
    private readonly List<MapPinEntry> _pins = new();
    private readonly ReadOnlyCollection<MapPinEntry> _pinsReadOnly;
    private readonly Lock _fileWriteGate = new();
    private readonly string? _customDirectory;

    // What one save writes, taken on the frame and read by the worker; reused, so only one save runs at a time.
    private byte[] _saveHeader = [];
    private int _saveHeaderLength;
    private readonly byte[] _saveRecord = new byte[(2 * sizeof(int)) + ExploredChunkSnapshot.PixelByteCount + ExploredChunkSnapshot.BiomeByteCount];
    private ExploredChunkSnapshot[] _saveChunks = [];
    private int _saveChunkCount;

    private ulong _boundSeed;
    private string _boundWorldId = "overworld";
    private string _boundCharacter = string.Empty;
    private bool _isBound;
    private long _nextPinId = 1;
    private long _activePinId;
    private (float TileX, float TileY)? _lastDeathTile;
    private bool _trackDeath;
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
        _customDirectory = storageDirectory;
        _poisReadOnly = _pois.AsReadOnly();
        _pinsReadOnly = _pins.AsReadOnly();
    }

    /// <summary>
    /// Gets or sets where the world is played: the server's address and port, or the single-player world (ADR-116). It
    /// is part of the file name, so set it before the first <see cref="BindWorld"/>.
    /// </summary>
    public string Place { get; set; } = string.Empty;

    /// <summary>Gets the number of explored chunks currently stored.</summary>
    public int ExploredChunkCount => _chunks.Count;

    /// <summary>Gets all permanently discovered landmarks.</summary>
    public IReadOnlyList<MapLandmark> DiscoveredPois => _poisReadOnly;

    /// <summary>Gets all player-placed pins (read-only view; mutate via archive methods).</summary>
    public ReadOnlyCollection<MapPinEntry> Pins => _pinsReadOnly;

    /// <summary>Monotonically increasing counter bumped whenever <see cref="BindWorld"/> switches world or character.</summary>
    public int BindVersion { get; private set; }

    /// <summary>Gets the active pin ID currently guiding the player, or <c>0</c> when none.</summary>
    public long ActivePinId => _activePinId;

    /// <summary>Gets the most recent recorded player death tile, if any.</summary>
    public (float TileX, float TileY)? LastDeathTile => _lastDeathTile;

    /// <summary>Gets whether the death marker itself is the active navigation target.</summary>
    public bool IsTrackingDeath => _trackDeath && _lastDeathTile.HasValue;

    /// <summary>Monotonically increasing revision bumped whenever any chunk snapshot or pin changes.</summary>
    public int Revision { get; private set; }

    /// <summary>Gets the lock the file is written under (tests hold it to change the map while a save is in flight).</summary>
    internal Lock FileWriteGate => _fileWriteGate;

    /// <summary>Gets the last background save, if one was started.</summary>
    internal Task? PendingSave => _pendingSaveTask;

    /// <summary>Attempts to read an explored chunk snapshot by chunk coordinates.</summary>
    internal bool TryGetChunkSnapshot(int chunkX, int chunkY, out ExploredChunkSnapshot? snapshot) =>
        _chunks.TryGetValue(Chunk2D.PackKey(chunkX, chunkY), out snapshot);

    /// <summary>Binds the archive to <paramref name="worldSeed"/>, <paramref name="characterName"/>, and <paramref name="worldId"/>, loading saved data if present.</summary>
    public void BindWorld(ulong worldSeed, string? characterName, string? worldId = null)
    {
        string normalizedChar = string.IsNullOrWhiteSpace(characterName) ? "default" : characterName.Trim();
        string normalizedWorld = string.IsNullOrWhiteSpace(worldId) ? "overworld" : worldId.Trim();
        if (_isBound
            && _boundSeed == worldSeed
            && string.Equals(_boundWorldId, normalizedWorld, StringComparison.OrdinalIgnoreCase)
            && string.Equals(_boundCharacter, normalizedChar, StringComparison.Ordinal))
        {
            return;
        }

        if (_isBound && _dirty)
        {
            this.TrySave(force: true);
        }

        this.ResetInMemory();
        _boundSeed = worldSeed;
        _boundWorldId = normalizedWorld;
        _boundCharacter = normalizedChar;
        _isBound = true;
        this.TryLoadFromDisk();
        this.BindVersion++;
        this.Revision++;
    }

    /// <summary>Marks an explored chunk as needing re-capture (e.g. a structure was built or demolished).</summary>
    public void InvalidateChunk(int chunkX, int chunkY)
    {
        long key = Chunk2D.PackKey(chunkX, chunkY);
        if (_chunks.ContainsKey(key))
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
                if (_chunks.TryGetValue(key, out ExploredChunkSnapshot? existing) && !needRebake)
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
                _chunks[key] = new ExploredChunkSnapshot(cx, cy, pixels, biomes) { BakeVersion = (existing?.BakeVersion ?? 0) + 1 };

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
        if (_chunks.TryGetValue(Chunk2D.PackKey(cx, cy), out ExploredChunkSnapshot? snap))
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
    internal bool IsChunkExplored(int chunkX, int chunkY) => _chunks.ContainsKey(Chunk2D.PackKey(chunkX, chunkY));

    /// <summary>Adds a new custom pin, enforcing <see cref="MaxPins"/> (returns <see langword="null"/> when full).</summary>
    public MapPinEntry? AddPin(float tileX, float tileY, MapPinIconKind icon, string? name, bool activateNavigation = true)
    {
        if (_pins.Count >= MaxPins)
        {
            return null;
        }

        string resolvedName = SanitizePinName(name);
        if (string.IsNullOrEmpty(resolvedName))
        {
            resolvedName = DefaultPinLabel(icon, _pins.Count + 1);
        }

        MapPinEntry entry = new(_nextPinId++, tileX, tileY, icon, resolvedName);
        _pins.Add(entry);
        if (activateNavigation)
        {
            _activePinId = entry.Id;
            _trackDeath = false;
        }

        this.MarkPinsChanged();
        return entry;
    }

    /// <summary>Finds a pin matching <paramref name="id"/>.</summary>
    public MapPinEntry? FindPin(long id)
    {
        for (int i = 0; i < _pins.Count; i++)
        {
            if (_pins[i].Id == id)
            {
                return _pins[i];
            }
        }

        return null;
    }

    /// <summary>Deletes pin <paramref name="id"/> (clears active route if it pointed here).</summary>
    public bool RemovePin(long id)
    {
        for (int i = 0; i < _pins.Count; i++)
        {
            if (_pins[i].Id == id)
            {
                _pins.RemoveAt(i);
                if (_activePinId == id)
                {
                    _activePinId = 0;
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

        _activePinId = id;
        if (id != 0)
        {
            _trackDeath = false;
        }

        this.MarkPinsChanged();
    }

    /// <summary>Records the local player's most recent death location.</summary>
    public void RecordDeathMarker(Vector2 worldPos, float tileSize)
    {
        float safeTile = MathF.Max(1f, tileSize);
        float tx = worldPos.X / safeTile;
        float ty = worldPos.Y / safeTile;
        if (_lastDeathTile is (float ox, float oy) && MathF.Abs(ox - tx) < 0.25f && MathF.Abs(oy - ty) < 0.25f)
        {
            return;
        }

        _lastDeathTile = (tx, ty);
        this.MarkPinsChanged();
    }

    /// <summary>Toggles navigation tracking toward the recorded death location.</summary>
    public void SetTrackDeathMarker(bool enabled)
    {
        if (enabled && !_lastDeathTile.HasValue)
        {
            return;
        }

        _trackDeath = enabled;
        if (enabled)
        {
            _activePinId = 0;
        }

        this.MarkPinsChanged();
    }

    /// <summary>Clears the recorded death marker.</summary>
    public void ClearDeathMarker()
    {
        if (!_lastDeathTile.HasValue && !_trackDeath)
        {
            return;
        }

        _lastDeathTile = null;
        _trackDeath = false;
        this.MarkPinsChanged();
    }

    /// <summary>Stops active navigation without deleting the underlying pin.</summary>
    public void ClearActiveNavigation()
    {
        if (_activePinId == 0 && !_trackDeath)
        {
            return;
        }

        _activePinId = 0;
        _trackDeath = false;
        this.MarkPinsChanged();
    }

    /// <summary>Resolves the active navigation target if a pin or death marker is currently tracked.</summary>
    public bool TryGetActiveTarget(out MapNavigationTarget target)
    {
        if (_activePinId != 0 && this.FindPin(_activePinId) is { } pin)
        {
            target = new MapNavigationTarget(pin.TileX, pin.TileY, pin.Icon, pin.Name, IsDeathMarker: false);
            return true;
        }

        if (_trackDeath && _lastDeathTile is (float dx, float dy))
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
        if ((dx * dx) + (dy * dy) <= arrivalRadiusTiles * arrivalRadiusTiles)
        {
            arrivedLabel = target.Label;
            if (target.IsDeathMarker)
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

    /// <summary>
    /// Persists pending exploration/pin changes when disk storage is enabled. Non-forced saves compress and flush on a
    /// background task so frame updates/renders never stall; forced saves await completion (shutdown / world switch).
    /// </summary>
    public void TrySave(bool force = false)
    {
        if (force && _pendingSaveTask is { IsCompleted: false } inFlight)
        {
            inFlight.GetAwaiter().GetResult();
        }

        if (!_isBound || !_dirty)
        {
            return;
        }

        string? filePath = this.ResolveSavePath();
        if (string.IsNullOrEmpty(filePath))
        {
            _dirty = false;
            _pinDirty = false;
            return;
        }

        if (!force && _pendingSaveTask is { IsCompleted: false })
        {
            return;
        }

        this.TakeSaveSnapshot();
        _dirty = false;
        _pinDirty = false;
        _saveCooldown = AutoSaveIntervalSeconds;

        if (force)
        {
            this.WriteSnapshot(filePath);
        }
        else
        {
            _pendingSaveTask = Task.Run(() => this.WriteSnapshot(filePath));
        }
    }

    // On the frame: the header (small) is serialized here; the chunks are immutable, so their references are enough.
    private void TakeSaveSnapshot()
    {
        // The most the header can take: the fixed fields, 9 bytes a landmark and, a pin, its fields and name.
        int headerBound = 64 + (_pois.Count * 9) + (MaxPins * (32 + Encoding.UTF8.GetMaxByteCount(24)));
        if (_saveHeader.Length < headerBound)
        {
            _saveHeader = new byte[headerBound];
        }

        using MemoryStream header = new(_saveHeader);
        using BinaryWriter bw = new(header, Encoding.UTF8);
        bw.Write(FileMagic);
        bw.Write(FileVersion);
        bw.Write(_boundSeed);
        bw.Write(_nextPinId);
        bw.Write(_activePinId);
        bw.Write(_lastDeathTile.HasValue);
        if (_lastDeathTile is (float dx, float dy))
        {
            bw.Write(dx);
            bw.Write(dy);
        }

        bw.Write(_trackDeath);

        bw.Write(_pois.Count);
        for (int i = 0; i < _pois.Count; i++)
        {
            MapLandmark poi = _pois[i];
            bw.Write(poi.TileX);
            bw.Write(poi.TileY);
            bw.Write((byte)poi.Type);
        }

        bw.Write(_pins.Count);
        for (int i = 0; i < _pins.Count; i++)
        {
            MapPinEntry pin = _pins[i];
            bw.Write(pin.Id);
            bw.Write(pin.TileX);
            bw.Write(pin.TileY);
            bw.Write((byte)pin.Icon);
            bw.Write(pin.Name);
        }

        bw.Write(_chunks.Count);
        bw.Flush();
        _saveHeaderLength = (int)header.Position;

        if (_saveChunks.Length < _chunks.Count)
        {
            _saveChunks = new ExploredChunkSnapshot[_chunks.Count + (_chunks.Count / 2)];
        }

        _chunks.Values.CopyTo(_saveChunks, 0);
        _saveChunkCount = _chunks.Count;
    }

    private void WriteSnapshot(string filePath)
    {
        lock (_fileWriteGate)
        {
            try
            {
                string? dir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(dir))
                {
                    _ = Directory.CreateDirectory(dir);
                }

                string tempPath = filePath + ".tmp";
                using (FileStream fs = new(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                using (DeflateStream deflate = new(fs, CompressionLevel.Fastest, leaveOpen: true))
                {
                    deflate.Write(_saveHeader, 0, _saveHeaderLength);
                    Span<byte> record = _saveRecord;
                    for (int i = 0; i < _saveChunkCount; i++)
                    {
                        ExploredChunkSnapshot chunk = _saveChunks[i];
                        BinaryPrimitives.WriteInt32LittleEndian(record, chunk.ChunkX);
                        BinaryPrimitives.WriteInt32LittleEndian(record[sizeof(int)..], chunk.ChunkY);
                        chunk.RgbaPixels.CopyTo(record[(2 * sizeof(int))..]);
                        chunk.Biomes.CopyTo(record[((2 * sizeof(int)) + ExploredChunkSnapshot.PixelByteCount)..]);
                        deflate.Write(record);
                    }
                }

                File.Move(tempPath, filePath, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Ignore disk write failure on restricted environments.
            }
            finally
            {
                Array.Clear(_saveChunks, 0, _saveChunkCount);
            }
        }
    }

    private void ResetInMemory()
    {
        _chunks.Clear();
        _dirtyChunks.Clear();
        _discoveredPoiKeys.Clear();
        _pois.Clear();
        _pins.Clear();
        _nextPinId = 1;
        _activePinId = 0;
        _lastDeathTile = null;
        _trackDeath = false;
        _dirty = false;
        _pinDirty = false;
        _saveCooldown = AutoSaveIntervalSeconds;
        _lastCaptureChunkX = int.MinValue;
        _lastCaptureChunkY = int.MinValue;
    }

    private void TryLoadFromDisk()
    {
        string? filePath = this.ResolveSavePath();
        if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
        {
            return;
        }

        try
        {
            using FileStream fs = new(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using DeflateStream deflate = new(fs, CompressionMode.Decompress);
            using BinaryReader br = new(deflate, Encoding.UTF8);

            if (br.ReadUInt32() != FileMagic || br.ReadInt32() != FileVersion)
            {
                return;
            }

            ulong seed = br.ReadUInt64();
            if (seed != _boundSeed)
            {
                return;
            }

            _nextPinId = Math.Max(1L, br.ReadInt64());
            _activePinId = br.ReadInt64();
            if (br.ReadBoolean())
            {
                _lastDeathTile = (br.ReadSingle(), br.ReadSingle());
            }

            _trackDeath = br.ReadBoolean();

            int poiCount = Math.Clamp(br.ReadInt32(), 0, 8192);
            for (int i = 0; i < poiCount; i++)
            {
                int tx = br.ReadInt32();
                int ty = br.ReadInt32();
                MapLandmarkKind type = (MapLandmarkKind)br.ReadByte();
                if (IsPersistentLandmark(type) && _discoveredPoiKeys.Add(Chunk2D.PackKey(tx, ty)))
                {
                    _pois.Add(new MapLandmark(tx, ty, type));
                }
            }

            int pinCount = Math.Clamp(br.ReadInt32(), 0, MaxPins);
            for (int i = 0; i < pinCount; i++)
            {
                long id = br.ReadInt64();
                float tx = br.ReadSingle();
                float ty = br.ReadSingle();
                MapPinIconKind icon = (MapPinIconKind)Math.Clamp(br.ReadByte(), (byte)0, (byte)MapPinIconKind.Star);
                string name = SanitizePinName(br.ReadString());
                _pins.Add(new MapPinEntry(id, tx, ty, icon, string.IsNullOrEmpty(name) ? DefaultPinLabel(icon, i + 1) : name));
                if (id >= _nextPinId)
                {
                    _nextPinId = id + 1;
                }
            }

            if (_activePinId != 0 && this.FindPin(_activePinId) is null)
            {
                _activePinId = 0;
            }

            int chunkCount = Math.Clamp(br.ReadInt32(), 0, 65536);
            for (int i = 0; i < chunkCount; i++)
            {
                int cx = br.ReadInt32();
                int cy = br.ReadInt32();
                byte[] pixels = br.ReadBytes(ExploredChunkSnapshot.PixelByteCount);
                byte[] biomes = br.ReadBytes(ExploredChunkSnapshot.BiomeByteCount);
                if (pixels.Length != ExploredChunkSnapshot.PixelByteCount || biomes.Length != ExploredChunkSnapshot.BiomeByteCount)
                {
                    break;
                }

                _chunks[Chunk2D.PackKey(cx, cy)] = new ExploredChunkSnapshot(cx, cy, pixels, biomes);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or EndOfStreamException)
        {
            this.ResetInMemory();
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

            long key = Chunk2D.PackKey(poi.TileX, poi.TileY);
            if (_discoveredPoiKeys.Add(key))
            {
                _pois.Add(new MapLandmark(poi.TileX, poi.TileY, landmarkKind));
            }
        }

        MapLandmarkKind caveKind = MapLandmarkMapper.FromCavePortal(world.Generator.CavePortalKind);
        if (caveKind != MapLandmarkKind.None && world.Generator.Caves is { } caves)
        {
            (int cellX, int cellY) = CaveEntranceResolver.CellOfChunk(chunk.ChunkX, chunk.ChunkY);
            CaveEntranceSite site = caves.GetCell(cellX, cellY);
            if (site.Exists && Chunk2D.ToChunkCoord(site.TileX) == chunk.ChunkX && Chunk2D.ToChunkCoord(site.TileY) == chunk.ChunkY)
            {
                long key = Chunk2D.PackKey(site.TileX, site.TileY);
                if (_discoveredPoiKeys.Add(key))
                {
                    _pois.Add(new MapLandmark(site.TileX, site.TileY, caveKind));
                }
            }
        }
    }

    private static bool IsPersistentLandmark(MapLandmarkKind type) =>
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
        if (_customDirectory is { Length: 0 })
        {
            return null;
        }

        string baseDir = string.IsNullOrEmpty(_customDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Carbon", "maps")
            : _customDirectory;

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

    private static string SanitizePinName(string? name)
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
