// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Pins;

namespace Carbon.Desktop.Hud.Minimap.Markers;

/// <summary>
/// Where the player is being led: the tracked pin, the mark of the last death or the trail to dropped gold, and whether
/// the player has arrived.
/// </summary>
internal sealed class WayMarker
{
    private readonly MapPins _pins;
    private readonly MapChanges _changes;
    private readonly DeathLootTracker _death = new();
    private ExploredMapData _map = new();
    private string _worldId = "overworld";

    public WayMarker(MapPins pins, MapChanges changes)
    {
        _pins = pins;
        _changes = changes;
    }

    /// <summary>Gets the pin that leads the player, or <c>0</c> when none.</summary>
    public long ActivePinId => _map.ActivePinId;

    /// <summary>Gets the most recent recorded player death tile, if any.</summary>
    public (float TileX, float TileY)? LastDeathTile => _map.LastDeathTile;

    /// <summary>Gets whether the death marker itself is the active navigation target.</summary>
    public bool IsTrackingDeath => _map.TrackDeath && _map.LastDeathTile.HasValue;

    /// <summary>Gets the way back to dropped gold while it lasts, else <see langword="null"/>.</summary>
    public DeathLootTrail? LootTrail => _death.Trail;

    /// <summary>Goes on with the marks of <paramref name="map"/>.</summary>
    public void Attach(ExploredMapData map) => _map = map;

    /// <summary>Sets the world the player is in.</summary>
    public void Enter(string worldId) => _worldId = worldId;

    /// <summary>Forgets the trail to dropped gold: it belongs to one character.</summary>
    public void DropTrail() => _death.Drop();

    /// <summary>Points at dropped gold, over any tracked pin, which stays tracked underneath.</summary>
    public void TrackLoot(DeathLootTrail trail)
    {
        ArgumentNullException.ThrowIfNull(trail);
        _death.Track(trail);
        _changes.Redraw();
    }

    /// <summary>Leads to pin <paramref name="id"/> (or to nothing when <c>0</c>); an unknown pin changes nothing.</summary>
    public void TrackPin(long id)
    {
        if (id != 0 && _pins.Find(id) is null)
        {
            return;
        }

        _death.Drop();
        _map.GuideToPin(id);
        _changes.Marked();
    }

    /// <summary>Records the local player's most recent death location.</summary>
    public void RecordDeath(Vector2 worldPos, float tileSize)
    {
        float safeTile = MathF.Max(1f, tileSize);
        float tx = worldPos.X / safeTile;
        float ty = worldPos.Y / safeTile;
        if (_map.LastDeathTile is (float ox, float oy) && MathF.Abs(ox - tx) < 0.25f && MathF.Abs(oy - ty) < 0.25f)
        {
            return;
        }

        _map.LastDeathTile = (tx, ty);
        _changes.Marked();
    }

    /// <summary>Starts or stops leading to the recorded death location.</summary>
    public void TrackDeath(bool enabled)
    {
        if (enabled && !_map.LastDeathTile.HasValue)
        {
            return;
        }

        _death.Drop();
        _map.GuideToDeath(enabled);
        _changes.Marked();
    }

    /// <summary>Clears the recorded death marker.</summary>
    public void ClearDeath()
    {
        _death.Drop();
        if (!_map.LastDeathTile.HasValue && !_map.TrackDeath)
        {
            return;
        }

        _map.ForgetDeath();
        _map.NavigationChosen = true;
        _changes.Marked();
    }

    /// <summary>Stops leading the player without deleting the pin or the mark.</summary>
    public void Stop()
    {
        if (_death.Trail is not null)
        {
            _death.Drop();
            _changes.Redraw();
            return;
        }

        if (_map.ActivePinId == 0 && !_map.TrackDeath)
        {
            return;
        }

        _map.StopGuiding();
        _changes.Marked();
    }

    /// <summary>Gets where the player is being led, if anywhere.</summary>
    public bool TryGetTarget(out MapNavigationTarget target)
    {
        if (_death.TryGetTarget(_worldId, out target))
        {
            return true;
        }

        if (_map.ActivePinId != 0 && _pins.Find(_map.ActivePinId) is { } pin)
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

    /// <summary>Checks whether the player arrived within <paramref name="arrivalRadiusTiles"/> of the target and clears it.</summary>
    public bool CheckArrival(Vector2 playerWorldPos, float tileSize, float arrivalRadiusTiles, out string arrivedLabel)
    {
        float safeTile = MathF.Max(1f, tileSize);
        Vector2 playerTile = playerWorldPos / safeTile;
        if (_death.Advance(playerTile, _worldId, out bool reached) is { } ended)
        {
            this.ClearDeathMarkOf(ended);
            if (reached)
            {
                arrivedLabel = GameText.Get("world_map.death_marker");
                return true;
            }
        }

        // While the trail lasts it is the target, and only the line above ends it.
        if (_death.Trail is null && this.TryGetTarget(out MapNavigationTarget target) &&
            Vector2.DistanceSquared(playerTile, new Vector2(target.TileX, target.TileY)) <= arrivalRadiusTiles * arrivalRadiusTiles)
        {
            arrivedLabel = target.Label;
            if (target.IsDeathMarker)
            {
                this.ClearDeath();
            }
            else
            {
                this.Stop();
            }

            return true;
        }

        arrivedLabel = string.Empty;
        return false;
    }

    // Takes the mark of a finished trail off the map of the death's world; the tracked pin shows again.
    private void ClearDeathMarkOf(DeathLootTrail trail)
    {
        if (DeathLootTracker.IsIn(trail, _worldId))
        {
            _map.ForgetDeath();
            _changes.Marked();
        }
        else
        {
            _changes.Redraw();
        }
    }
}
