// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Chests;

/// <summary>JSON shape of <c>resources/config/village_chests.json</c> (server-only, ADR-072). Never served over config sync.</summary>
public sealed record VillageChestDocument
{
    /// <summary>Gets or sets the schema version.</summary>
    public int Version { get; set; }

    /// <summary>Gets or sets the share of villages, in percent, whose chests stay empty, shrines aside.</summary>
    public int EmptyVillagePercent { get; set; }

    /// <summary>Gets or sets the fewest chests filled in a village that has any.</summary>
    public int MinStockedChests { get; set; }

    /// <summary>Gets or sets the most chests filled in one village.</summary>
    public int MaxStockedChests { get; set; }

    /// <summary>Gets or sets the chests of houses.</summary>
    public VillageChestBuildingEntry House { get; set; } = new();

    /// <summary>Gets or sets the chests of smithies.</summary>
    public VillageChestBuildingEntry Smithy { get; set; } = new();

    /// <summary>Gets or sets the chests of general stores.</summary>
    public VillageChestBuildingEntry Store { get; set; } = new();

    /// <summary>Gets or sets the chests of ore exchanges.</summary>
    public VillageChestBuildingEntry OreExchange { get; set; } = new();

    /// <summary>Gets or sets the chests of food markets.</summary>
    public VillageChestBuildingEntry FoodMarket { get; set; } = new();

    /// <summary>Gets or sets the chests of shrines, which the limit of a village does not count against.</summary>
    public VillageChestBuildingEntry Shrine { get; set; } = new();
}
