// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing;
using Carbon.Desktop.Abstractions.Localization;

namespace Carbon.Desktop.Abstractions.World.Activities;

/// <summary>A fish's weight and size as a player reads them (ADR-209).</summary>
public static class FishWords
{
    /// <summary>Gets grams below one kilogram, else kilograms with one decimal.</summary>
    public static string Weight(uint grams)
    {
        if (grams < 1000U)
        {
            return GameText.Format("fishing.weight_g", new TextArg("weight", grams));
        }

        return GameText.Format("fishing.weight_kg", new TextArg("weight", grams / 1000.0, decimals: 1));
    }

    /// <summary>Gets the word of a size, or an empty string for none.</summary>
    public static string Size(FishSize size) => size switch
    {
        FishSize.Small => GameText.Get("fishing.size_small"),
        FishSize.Common => GameText.Get("fishing.size_common"),
        FishSize.Large => GameText.Get("fishing.size_large"),
        FishSize.Giant => GameText.Get("fishing.size_giant"),
        FishSize.None or _ => string.Empty,
    };
}
