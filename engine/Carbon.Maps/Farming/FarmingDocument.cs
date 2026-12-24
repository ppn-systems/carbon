// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Maps.Farming;

/// <summary>JSON shape of <c>resources/config/farming.json</c>, synced to clients (ADR-103 D8).</summary>
public sealed class FarmingDocument
{
    /// <summary>Gets or sets the document version.</summary>
    public int Version { get; set; }

    /// <summary>Gets or sets how long one watering lasts, in seconds.</summary>
    public int WaterSeconds { get; set; }

    /// <summary>Gets or sets how many plots one character may have.</summary>
    public int PlotLimit { get; set; }

    /// <summary>Gets or sets how many sprinklers of both kinds one character may have (ADR-125).</summary>
    public int SprinklerLimit { get; set; }

    /// <summary>Gets or sets how many tiles around it a sprinkler waters.</summary>
    public int SprinklerRadius { get; set; }

    /// <summary>Gets or sets how many tiles around it a steel sprinkler waters.</summary>
    public int SteelSprinklerRadius { get; set; }

    /// <summary>Gets or sets the item code of the watering can.</summary>
    public string WateringCan { get; set; } = string.Empty;

    /// <summary>Gets or sets the item code of the hoe.</summary>
    public string Hoe { get; set; } = string.Empty;

    /// <summary>Gets or sets the crops.</summary>
    public List<CropDocument> Crops { get; set; } = [];
}
