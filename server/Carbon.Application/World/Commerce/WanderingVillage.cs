// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Economy.Trading;
using Carbon.Maps.Landmarks;

namespace Carbon.Application.World.Commerce;

/// <summary>A village the wandering trader may visit (ADR-089), and what is known of the visit of this window.</summary>
internal sealed class WanderingVillage(PointOfInterest poi, ulong key)
{
    public PointOfInterest Poi { get; } = poi;

    public ulong Key { get; } = key;

    public Vector2 Center { get; } = new(poi.TileX, poi.TileY);

    public string[] Args { get; } =
        [poi.TileX.ToString(CultureInfo.InvariantCulture), poi.TileY.ToString(CultureInfo.InvariantCulture)];

    /// <summary>Gets the characters who heard that the trader is there.</summary>
    public HashSet<Guid> Told { get; } = [];

    /// <summary>Gets the characters who heard that the trader is leaving.</summary>
    public HashSet<Guid> Warned { get; } = [];

    public long Window { get; set; } = long.MinValue;

    public bool HasVisit { get; set; }

    public long ArrivesAt { get; set; }

    public long DepartsAt => this.ArrivesAt + WanderingSchedule.VisitSeconds;

    /// <summary>Gets or sets the trader standing there; 0 when none.</summary>
    public ulong NetworkId { get; set; }

    public bool IsPresent(long now) => this.HasVisit && now >= this.ArrivesAt && now < this.DepartsAt;
}
