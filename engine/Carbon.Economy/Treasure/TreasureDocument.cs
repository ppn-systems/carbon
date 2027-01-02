// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Treasure;

/// <summary>JSON shape of <c>resources/config/treasure.json</c> (server-only, ADR-088 D7). Never served over config sync.</summary>
public sealed record TreasureDocument
{
    /// <summary>Gets or sets the schema version.</summary>
    public int Version { get; set; }

    /// <summary>Gets or sets the radius of the circle drawn on the map, in tiles.</summary>
    public int CircleRadiusTiles { get; set; }

    /// <summary>Gets or sets how long one dig takes, in seconds.</summary>
    public float DigSeconds { get; set; }

    /// <summary>Gets or sets how close a dig must be to find the treasure, in tiles.</summary>
    public float FindRadiusTiles { get; set; }

    /// <summary>Gets or sets the distance answered with "very near", in tiles.</summary>
    public float VeryNearTiles { get; set; }

    /// <summary>Gets or sets the distance answered with "near", in tiles.</summary>
    public float NearTiles { get; set; }

    /// <summary>Gets or sets the least distance from the player a treasure is hidden at, in tiles.</summary>
    public int MinDistanceTiles { get; set; }

    /// <summary>Gets or sets the greatest distance from the player a treasure is hidden at, in tiles.</summary>
    public int MaxDistanceTiles { get; set; }

    /// <summary>Gets or sets how far from the treasure the digger counts as gone away, in tiles.</summary>
    public float GuardLeashTiles { get; set; }

    /// <summary>Gets or sets how long the digger may stay away before the guards vanish, in seconds.</summary>
    public float GuardAwaySeconds { get; set; }

    /// <summary>Gets or sets the fewest guards.</summary>
    public int MinGuards { get; set; }

    /// <summary>Gets or sets the most guards.</summary>
    public int MaxGuards { get; set; }

    /// <summary>Gets or sets the chance an elite, champion or mythic kill drops a map.</summary>
    public float EliteMapChance { get; set; }

    /// <summary>Gets or sets the chance a boss kill drops a map.</summary>
    public float BossMapChance { get; set; }

    /// <summary>Gets or sets the chance a crypt chest holds a map.</summary>
    public float CryptChestMapChance { get; set; }

    /// <summary>Gets or sets the chance that the old chest of a freed outpost holds a map (ADR-205 D9).</summary>
    public float OutpostChestMapChance { get; set; }

    /// <summary>Gets or sets the real hours after a fill before an emptied crypt chest can be filled again (ADR-126 D2).</summary>
    public float CryptRefillHours { get; set; }

    /// <summary>Gets or sets the guards and the chest of the wrecks and drowned temples (ADR-211).</summary>
    public SeaPlaceEntry SeaPlaces { get; set; } = new();

    /// <summary>Gets or sets what a motherlode pays and when it is back (ADR-194 D8, D10).</summary>
    public MotherlodeEntry Motherlode { get; set; } = new();

    /// <summary>Gets or sets what the great rocks hold (ADR-228 D3).</summary>
    public GreatRockEntry GreatRocks { get; set; } = new();

    /// <summary>Gets or sets the chance a landed fish comes with a map.</summary>
    public float FishingMapChance { get; set; }

    /// <summary>Gets or sets the maps, lowest first.</summary>
    public IReadOnlyList<TreasureMapEntry> Maps { get; set; } = [];

    /// <summary>Gets or sets the chest loot of the mines, weakest band first (ADR-194 D5).</summary>
    public IReadOnlyList<MineBandEntry> MineBands { get; set; } = [];
}
