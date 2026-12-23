// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Tower;

/// <summary>Root of <c>tower.json</c> (server-only, ADR-095 D6).</summary>
public sealed record TowerDocument
{
    /// <summary>Gets or sets the schema version.</summary>
    public int Version { get; set; }

    /// <summary>Gets or sets the time limit of one floor, in seconds.</summary>
    public int FloorSeconds { get; set; }

    /// <summary>Gets or sets the rest between two floors, in seconds.</summary>
    public int BreakSeconds { get; set; }

    /// <summary>Gets or sets how long a disconnected climber may stay away before the run is lost, in seconds.</summary>
    public int ReconnectSeconds { get; set; }

    /// <summary>Gets or sets the monster level on floor 1.</summary>
    public int FirstFloorLevel { get; set; }

    /// <summary>Gets or sets the monster level on the last floor.</summary>
    public int LastFloorLevel { get; set; }

    /// <summary>Gets or sets the floor bands, one per milestone, lowest first.</summary>
    public IReadOnlyList<TowerBandEntry> Bands { get; set; } = [];
}
