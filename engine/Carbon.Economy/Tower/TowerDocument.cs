// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Tower;

/// <summary>Root of <c>tower.json</c> (server-only, ADR-095 D6, ADR-225).</summary>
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

    /// <summary>Gets or sets the highest level the monster curves are followed to.</summary>
    public int TopLevel { get; set; }

    /// <summary>Gets or sets the share health and damage grow by with every floor above <see cref="TopLevel"/>.</summary>
    public float Growth { get; set; }

    /// <summary>Gets or sets what every monster of a floor starts from.</summary>
    public TowerStrengthEntry Monster { get; set; } = new();

    /// <summary>Gets or sets what every boss starts from.</summary>
    public TowerStrengthEntry Boss { get; set; } = new();

    /// <summary>Gets or sets the floor bands, lowest first.</summary>
    public IReadOnlyList<TowerBandEntry> Bands { get; set; } = [];

    /// <summary>Gets or sets what changes with the height, lowest first.</summary>
    public IReadOnlyList<TowerHeightEntry> Heights { get; set; } = [];
}
