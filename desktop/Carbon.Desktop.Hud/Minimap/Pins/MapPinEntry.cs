// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Hud.Minimap.Pins;

/// <summary>A named, persistent waypoint pin placed on the World Map.</summary>
public sealed class MapPinEntry
{
    /// <summary>Maximum number of custom pins saved per world and character.</summary>
    public const int MaxPerMap = 24;

    /// <summary>Longest name a pin keeps.</summary>
    public const int MaxNameLength = 24;

    /// <summary>Initializes a new instance of the <see cref="MapPinEntry"/> class.</summary>
    public MapPinEntry(long id, float tileX, float tileY, MapPinIconKind icon, string name)
    {
        this.Id = id;
        this.TileX = tileX;
        this.TileY = tileY;
        this.Icon = icon;
        this.Name = name ?? string.Empty;
    }

    /// <summary>Unique identifier within the map archive.</summary>
    public long Id { get; }

    /// <summary>World tile X coordinate.</summary>
    public float TileX { get; internal set; }

    /// <summary>World tile Y coordinate.</summary>
    public float TileY { get; internal set; }

    /// <summary>Chosen pin icon symbol.</summary>
    public MapPinIconKind Icon { get; internal set; }

    /// <summary>User-editable pin label (mutated through <see cref="ExploredMapArchive.RenamePin"/>).</summary>
    public string Name { get; internal set; }

    /// <summary>Gets the name as a pin keeps it: trimmed and cut to <see cref="MaxNameLength"/>, empty when there is none.</summary>
    internal static string CleanName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        string trimmed = name.Trim();
        return trimmed.Length <= MaxNameLength ? trimmed : trimmed[..MaxNameLength];
    }

    /// <summary>Gets the name of a pin the player did not name.</summary>
    internal static string DefaultName(MapPinIconKind icon, int index)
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
