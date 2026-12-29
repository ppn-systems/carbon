// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Economy.Fishing;

/// <summary>One fish inside <c>fishing.json</c>.</summary>
public sealed record FishingFishEntry
{
    /// <summary>Gets or sets the fish's item code.</summary>
    public string Item { get; set; } = string.Empty;

    /// <summary>Gets or sets the roll weight among the fish that can bite in the same place and hour.</summary>
    public int Weight { get; set; }

    /// <summary>Gets or sets the water depth tiers (<c>Shore</c> to <c>Abyss</c>) the fish lives in.</summary>
    public IReadOnlyList<string> Tiers { get; set; } = [];

    /// <summary>Gets or sets the first hour (<c>0..23</c>) the fish bites.</summary>
    public int FromHour { get; set; }

    /// <summary>Gets or sets the hour (<c>1..24</c>) it stops; below <see cref="FromHour"/> the window passes midnight.</summary>
    public int ToHour { get; set; }

    /// <summary>Gets or sets the biomes under the fisher's feet it needs; empty means any.</summary>
    public IReadOnlyList<string> Biomes { get; set; } = [];

    /// <summary>Gets or sets the item code of the worst rod that can land it.</summary>
    public string MinRod { get; set; } = string.Empty;

    /// <summary>Gets or sets how hard the fish is to land, <c>1..100</c>.</summary>
    public int Difficulty { get; set; }

    /// <summary>Gets or sets how it moves: a <see cref="FishTemperament"/> name in lower case.</summary>
    public string Temperament { get; set; } = string.Empty;

    /// <summary>Gets or sets the least weight of the species, in grams.</summary>
    public int MinGrams { get; set; }

    /// <summary>Gets or sets the greatest weight of the species, in grams.</summary>
    public int MaxGrams { get; set; }
}
