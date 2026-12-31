// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Hud.Crafting.Forge;

/// <summary>The one sentence that says what a series of attempts did.</summary>
internal static class ForgeSeriesText
{
    /// <summary>
    /// Says why the series ended, after how many attempts, and the level it left where that is news. A single attempt says
    /// its outcome, as it always did.
    /// </summary>
    public static string Describe(CachedText text, ForgeSeriesView series)
    {
        if (series.Attempts <= 1 && series.Stop is SeriesStop.CountUsed or SeriesStop.Reached or SeriesStop.Broken)
        {
            return ForgeOutcomeStyle.DescribeOutcome(text, series.Net, series.NewLevel);
        }

        bool one = series.Attempts == 1;
        bool dropped = series.NewLevel < series.PreviousLevel;
        string key = series.Stop switch
        {
            SeriesStop.Reached => one ? "forge.series.reached.one" : "forge.series.reached.other",
            SeriesStop.Broken => one ? "forge.series.broken.one" : "forge.series.broken.other",
            SeriesStop.ShortOfGold => one ? "forge.series.short_gold.one" : "forge.series.short_gold.other",
            SeriesStop.ShortOfMaterial => one ? "forge.series.short_material.one" : "forge.series.short_material.other",
            SeriesStop.ShortOfProtection => one ? "forge.series.short_scroll.one" : "forge.series.short_scroll.other",
            SeriesStop.CountUsed or SeriesStop.None or _ => dropped ? "forge.series.dropped" : "forge.series.no_rise",
        };
        return text.Format(key, new TextArg("count", series.Attempts), new TextArg("level", series.NewLevel));
    }
}
