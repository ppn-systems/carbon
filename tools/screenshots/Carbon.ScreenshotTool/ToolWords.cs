// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;

namespace Carbon.ScreenshotTool;

/// <summary>The scenario words that only this tool reads: the one place they are read. The client's own words are <c>DesktopOptions</c>.</summary>
internal sealed class ToolWords
{
    /// <summary>Gets <c>CARBON_CAPTURE_TRAVEL</c>, the world to fly to.</summary>
    public string? Travel { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_JOURNEY</c>, the journey to prepare.</summary>
    public string? Journey { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_FLIGHT_FRAME</c>.</summary>
    public string? FlightFrame { get; init; }

    /// <summary>Gets whether <c>CARBON_CAPTURE_REDUCE_MOTION=1</c>.</summary>
    public bool ReduceMotion { get; init; }

    /// <summary>Gets <c>CARBON_PREVIEW_AGE</c>, seconds into a moment preview at the shot.</summary>
    public string? PreviewAge { get; init; }

    /// <summary>Gets <c>CARBON_OMEN_SECONDS</c>, the time left of the boss omen sample; 40 when not given.</summary>
    public float OmenSeconds { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_CAST</c>, the skill to cast.</summary>
    public string? Cast { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_ACT</c>, the work to do.</summary>
    public string? Act { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_VOYAGE</c>, the sailing plan.</summary>
    public string? Voyage { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_FISHING</c>, the fishing plan.</summary>
    public string? Fishing { get; init; }

    /// <summary>Gets <c>CARBON_CAPTURE_SUMMON</c>, the monsters to call.</summary>
    public string Summon { get; init; } = string.Empty;

    /// <summary>Gets <c>CARBON_CAPTURE_STEPS</c>, the requests whose notice is shown.</summary>
    public string Steps { get; init; } = string.Empty;

    /// <summary>Gets whether <c>CARBON_EQUIP_ARMOR=1</c>.</summary>
    public bool EquipArmor { get; init; }

    /// <summary>Gets <c>CARBON_AUCTION_PRICE</c>, the price of the first listing; 250 when not given.</summary>
    public long AuctionPrice { get; init; }

    /// <summary>Gets <c>CARBON_CRAFTING_SEARCH</c>.</summary>
    public string? CraftingSearch { get; init; }

    /// <summary>Gets <c>CARBON_CRAFTING_ITEM</c>.</summary>
    public string? CraftingItem { get; init; }

    /// <summary>Reads the words with <paramref name="get"/>, the environment's reader.</summary>
    public static ToolWords Read(Func<string, string?> get)
    {
        ArgumentNullException.ThrowIfNull(get);
        return new ToolWords
        {
            Travel = get("CARBON_CAPTURE_TRAVEL"),
            Journey = get("CARBON_CAPTURE_JOURNEY"),
            FlightFrame = get("CARBON_CAPTURE_FLIGHT_FRAME"),
            ReduceMotion = get("CARBON_CAPTURE_REDUCE_MOTION") == "1",
            PreviewAge = get("CARBON_PREVIEW_AGE"),
            OmenSeconds = float.TryParse(get("CARBON_OMEN_SECONDS"), CultureInfo.InvariantCulture, out float seconds) ? seconds : 40f,
            Cast = get("CARBON_CAPTURE_CAST"),
            Act = get("CARBON_CAPTURE_ACT"),
            Voyage = get("CARBON_CAPTURE_VOYAGE"),
            Fishing = get("CARBON_CAPTURE_FISHING"),
            Summon = get("CARBON_CAPTURE_SUMMON") ?? string.Empty,
            Steps = get("CARBON_CAPTURE_STEPS") ?? string.Empty,
            EquipArmor = get("CARBON_EQUIP_ARMOR") == "1",
            AuctionPrice = long.TryParse(get("CARBON_AUCTION_PRICE"), NumberStyles.None, CultureInfo.InvariantCulture, out long price) && price > 0L
                ? price
                : 250L,
            CraftingSearch = get("CARBON_CRAFTING_SEARCH"),
            CraftingItem = get("CARBON_CRAFTING_ITEM"),
        };
    }
}
