// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.VectorArt;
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
    /// <summary>Initializes a new instance of the <see cref="ExploredMapArchive"/> class.</summary>
    /// <param name="storageDirectory">
    /// Optional storage folder; pass <see langword="null"/> for default <c>%LOCALAPPDATA%/Carbon/maps</c>, or
    /// <see cref="string.Empty"/> for in-memory only (tests).
    /// </param>
    public ExploredMapArchive(string? storageDirectory = null)
    {
        _directory = storageDirectory ?? PlayerDataFolder.Of("maps");
        this.Chunks = new ExploredChunks(_changes);
    }

    /// <summary>
    /// Gets or sets where the world is played: the server's address and port, or the single-player world (ADR-116). It
    /// is part of the file name, so set it before the first <see cref="BindWorld"/>.
    /// </summary>
    public string Place { get; set; } = string.Empty;

    /// <summary>Gets the explored ground of the bound map.</summary>
    internal ExploredChunks Chunks { get; }

    /// <summary>Gets all player-placed pins (read-only view; mutate via archive methods).</summary>
    public ReadOnlyCollection<MapPinEntry> Pins => _map.PinsReadOnly;

    /// <summary>Gets the active pin ID currently guiding the player, or <c>0</c> when none.</summary>
    public long ActivePinId => _map.ActivePinId;

    /// <summary>Gets the most recent recorded player death tile, if any.</summary>
    public (float TileX, float TileY)? LastDeathTile => _map.LastDeathTile;

    /// <summary>Gets the way back to dropped gold while it lasts, else <see langword="null"/>.</summary>
    public DeathLootTrail? LootTrail => _death.Trail;

    private readonly DeathLootTracker _death = new();

    /// <summary>Points at dropped gold, over any tracked pin, which stays tracked underneath.</summary>
    public void TrackLoot(DeathLootTrail trail)
    {
        ArgumentNullException.ThrowIfNull(trail);
        _death.Track(trail);
        _changes.Redraw();
    }

    /// <summary>Gets whether the death marker itself is the active navigation target.</summary>
    public bool IsTrackingDeath => _map.TrackDeath && _map.LastDeathTile.HasValue;

    /// <inheritdoc cref="MapChanges.Revision"/>
    public int Revision => _changes.Revision;

    /// <summary>Gets the lock the file is written under (tests hold it to change the map while a save is in flight).</summary>
    internal Lock FileWriteGate => _worker.Gate;

    /// <summary>Gets the last background save, if one was started.</summary>
    internal Task? PendingSave => _worker.PendingSave;

    /// <summary>Gets the read of the bound map while it has not arrived.</summary>
    internal Task? PendingLoad => _loading;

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
            _death.Drop();
        }

        _boundSeed = worldSeed;
        _boundWorldId = normalizedWorld;
        _boundCharacter = normalizedChar;
        _isBound = true;
        if (this.ResolveSavePath() is { } path)
        {
            _loading = _worker.Read(path, worldSeed);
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

    // Its own method so the closure is made only when a map has arrived: BindWorld runs twice a frame.
    private void Adopt(ExploredMapData saved)
    {
        saved.Absorb(_map);
        _map = saved;
        _loading = null;
        this.Chunks.Adopt(saved);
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
    }

    /// <summary>Adds a new custom pin, enforcing <see cref="MapPinEntry.MaxPerMap"/> (returns <see langword="null"/> when full).</summary>
    public MapPinEntry? AddPin(float tileX, float tileY, MapPinIconKind icon, string? name, bool activateNavigation = true)
    {
        if (_map.Pins.Count >= MapPinEntry.MaxPerMap)
        {
            return null;
        }

        string resolvedName = MapPinEntry.CleanName(name);
        if (string.IsNullOrEmpty(resolvedName))
        {
            resolvedName = MapPinEntry.DefaultName(icon, _map.Pins.Count + 1);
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

        string sanitized = MapPinEntry.CleanName(newName);
        if (string.IsNullOrEmpty(sanitized))
        {
            sanitized = MapPinEntry.DefaultName(pin.Icon, 1);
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

        _death.Drop();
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

        _death.Drop();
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
        _death.Drop();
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
            _death.Drop();
            _changes.Redraw();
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
        if (_death.TryGetTarget(_boundWorldId, out target))
        {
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
        float safeTile = MathF.Max(1f, tileSize);
        Vector2 playerTile = playerWorldPos / safeTile;
        if (_death.Advance(playerTile, _boundWorldId, out bool reached) is { } ended)
        {
            this.ClearDeathMarkOf(ended);
            if (reached)
            {
                arrivedLabel = GameText.Get("world_map.death_marker");
                return true;
            }
        }

        // While the trail lasts it is the target, and only the line above ends it.
        if (_death.Trail is null && this.TryGetActiveTarget(out MapNavigationTarget target) &&
            Vector2.DistanceSquared(playerTile, new Vector2(target.TileX, target.TileY)) <= arrivalRadiusTiles * arrivalRadiusTiles)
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

    // Takes the mark of a finished trail off the map of the death's world; the tracked pin shows again.
    private void ClearDeathMarkOf(DeathLootTrail trail)
    {
        if (DeathLootTracker.IsIn(trail, _boundWorldId))
        {
            _map.LastDeathTile = null;
            _map.TrackDeath = false;
            this.MarkPinsChanged();
        }
        else
        {
            _changes.Redraw();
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

    private void MarkPinsChanged() => _changes.Marked();

    private string? ResolveSavePath() => _directory is { Length: > 0 } folder
        ? Path.Combine(folder, ExploredMapFileName.Of(_boundWorldId, _boundSeed, _boundCharacter, this.Place))
        : null;
}
