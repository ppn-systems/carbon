// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Sources;

/// <summary>Where a material is come by.</summary>
public enum ItemSourceKind : byte
{
    /// <summary>Harvested from a prop; the id is its <c>props.json</c> harvest key.</summary>
    Prop = 0,

    /// <summary>Dropped by a monster; the id is its <c>monsters.json</c> id.</summary>
    Monster = 1,

    /// <summary>Fished up; the id is empty.</summary>
    Fishing = 2,

    /// <summary>Grown on a farm plot; the id is the <c>farming.json</c> crop id.</summary>
    Farming = 3,

    /// <summary>Sold by a trader; the id is its <c>traders.json</c> profile id.</summary>
    Trader = 4,

    /// <summary>Given by a cleared party rift; the id is empty.</summary>
    Rift = 5,

    /// <summary>Left by food that went off; the id is empty.</summary>
    Spoilage = 6,
}
