// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.ObjectModel;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Pins;

namespace Carbon.Desktop.Hud.Minimap.Markers;

/// <summary>The player's pins on the bound map: adding, renaming, icons and deleting.</summary>
internal sealed class MapPins
{
    private readonly MapChanges _changes;
    private ExploredMapData _map = new();

    public MapPins(MapChanges changes) => _changes = changes;

    /// <summary>Gets all player-placed pins, oldest first.</summary>
    public ReadOnlyCollection<MapPinEntry> All => _map.PinsReadOnly;

    /// <summary>Gets how many pins there are.</summary>
    public int Count => _map.Pins.Count;

    /// <summary>
    /// Raised when the pins are bound to another map: another world or character, or the saved map of this one as it
    /// arrives. A number held from before then names another pin, or none.
    /// </summary>
    public event Action? Rebound;

    /// <summary>Goes on with the pins of <paramref name="map"/>.</summary>
    public void Attach(ExploredMapData map)
    {
        _map = map;
        this.Rebound?.Invoke();
    }

    /// <summary>Adds a pin; <see langword="null"/> when <see cref="MapPinEntry.MaxPerMap"/> are saved already.</summary>
    public MapPinEntry? Add(float tileX, float tileY, MapPinIconKind icon, string? name, bool activateNavigation = true)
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
            _map.GuideToPin(entry.Id);
        }

        _changes.Marked();
        return entry;
    }

    /// <summary>Finds a pin matching <paramref name="id"/>.</summary>
    public MapPinEntry? Find(long id)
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

    /// <summary>Deletes pin <paramref name="id"/> (clears the route if it led there).</summary>
    public bool Remove(long id)
    {
        if (this.Find(id) is not { } pin)
        {
            return false;
        }

        _ = _map.Pins.Remove(pin);
        _map.ForgetPin(id);
        _changes.Marked();
        return true;
    }

    /// <summary>Renames an existing pin.</summary>
    public bool Rename(long id, string? newName)
    {
        if (this.Find(id) is not { } pin)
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
        _changes.Marked();
        return true;
    }

    /// <summary>Updates the icon of an existing pin.</summary>
    public bool SetIcon(long id, MapPinIconKind icon)
    {
        if (this.Find(id) is not { } pin)
        {
            return false;
        }

        if (pin.Icon != icon)
        {
            pin.Icon = icon;
            _changes.Marked();
        }

        return true;
    }
}
