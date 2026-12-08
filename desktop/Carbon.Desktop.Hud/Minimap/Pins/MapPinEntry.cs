// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Hud.Minimap.Pins;

/// <summary>A named, persistent waypoint pin placed on the World Map.</summary>
public sealed class MapPinEntry
{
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
}
