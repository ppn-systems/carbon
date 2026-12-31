// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Treasure;

namespace Carbon.Desktop.Abstractions.World.Activities;

/// <summary>What is said of each thing that happens on a treasure hunt, for the tracker's card and the notices alike.</summary>
public static class TreasureEventText
{
    /// <summary>Gets the localization key that says <paramref name="happened"/>, or <see langword="null"/>.</summary>
    public static string? KeyOf(TreasureEvent happened) => happened switch
    {
        TreasureEvent.Searching => "treasure.searching",
        TreasureEvent.Circle => "treasure.circle",
        TreasureEvent.Digging => "treasure.digging",
        TreasureEvent.DigCancelled => "treasure.cancelled",
        TreasureEvent.Far => "treasure.far",
        TreasureEvent.Near => "treasure.near",
        TreasureEvent.VeryNear => "treasure.very_near",
        TreasureEvent.Guarded => "treasure.guarded",
        TreasureEvent.GuardsGone => "treasure.guards_gone",
        TreasureEvent.Found => "treasure.found",
        TreasureEvent.Abandoned => "treasure.abandoned",
        TreasureEvent.NoSite => "treasure.no_site",
        TreasureEvent.None or _ => null,
    };
}
