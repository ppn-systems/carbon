// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Hud.Crafting;

/// <summary>The one sentence that says what a series of drilling did.</summary>
internal static class DrillText
{
    /// <summary>Says why the series ended and after how many attempts.</summary>
    public static string Describe(CachedText text, DrillSeriesView series)
    {
        bool one = series.Attempts == 1;
        string key = series.Stop switch
        {
            SeriesStop.Reached => one ? "forge.drill.opened.one" : "forge.drill.opened.other",
            SeriesStop.ShortOfGold => one ? "forge.drill.short_gold.one" : "forge.drill.short_gold.other",
            SeriesStop.ShortOfMaterial => one ? "forge.drill.short_bit.one" : "forge.drill.short_bit.other",
            SeriesStop.CountUsed or SeriesStop.Broken or SeriesStop.ShortOfProtection or SeriesStop.None or _ =>
                one ? "forge.drill.missed.one" : "forge.drill.missed.other",
        };
        return text.Format(key, new TextArg("count", series.Attempts));
    }
}
