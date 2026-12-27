// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Carbon.Economy.Config.Modeling;

/// <summary>
/// The designed way up (<c>economy.json → designTargets.wayUp</c>, ADR-186): when the last Power Realms are reached and
/// how long a stage may stall. Not used at runtime; the balance simulation judges the configured game against it.
/// </summary>
public sealed record WayUpTargets
{
    /// <summary>Gets the hours of play at which each named Power Realm is to be reached, by realm tier.</summary>
    [JsonRequired]
    public required IReadOnlyDictionary<int, double> RealmHours { get; set; }

    /// <summary>Gets the accepted distance from <see cref="RealmHours"/>, as a share of the target.</summary>
    [JsonRequired]
    public double RealmHoursTolerance { get; set; }

    /// <summary>Gets the hours from which a stage is judged.</summary>
    [JsonRequired]
    public double JudgedStageHours { get; set; }

    /// <summary>Gets how many times the mean of its two neighbours a stage may take.</summary>
    [JsonRequired]
    public double StageOverNeighbours { get; set; }

    /// <summary>Gets the share of a stage that may be spent at veins.</summary>
    [JsonRequired]
    public double VeinShare { get; set; }

    /// <summary>Gets the hours at its veins the ore of one kit may take.</summary>
    [JsonRequired]
    public double KitOreHours { get; set; }
}
