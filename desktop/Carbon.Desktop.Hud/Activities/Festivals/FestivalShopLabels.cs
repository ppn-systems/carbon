// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Contracts.Common.Seasons;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Common;
using Carbon.Economy.Seasons;

namespace Carbon.Desktop.Hud.Activities.Festivals;

/// <summary>The cached text of the festival shop, formatted only when what it shows changes (core rule 4).</summary>
internal sealed class FestivalShopLabels
{
    private readonly CachedLabel<(SyncedItemCatalog Items, uint Item, int Version)>[] _names = CachedLabel<(SyncedItemCatalog Items, uint Item, int Version)>.Rows(FestivalWindowLayout.MaxRows);
    private readonly CachedLabel<(SyncedItemCatalog Items, uint Token, int Price, int Version)>[] _prices = CachedLabel<(SyncedItemCatalog Items, uint Token, int Price, int Version)>.Rows(FestivalWindowLayout.MaxRows);
    private readonly CachedLabel<(SyncedItemCatalog Items, uint Token, SeasonKind Season, int Count, int Version)> _tokens = new();
    private readonly CachedLabel<(long Ends, int Version)> _ends = new();

    /// <summary>The line saying how many event tokens the bag holds.</summary>
    public string Tokens(SyncedItemCatalog items, Festival festival, SeasonKind season, int held, int version) =>
        _tokens.Get(
            (items, festival.TokenItemId, season, held, version),
            static k => GameText.Format("season.shop.tokens", new TextArg("count", k.Count), new TextArg("token", k.Items.GetDisplayName(k.Token))));

    /// <summary>The line saying the last day of the event.</summary>
    public string Ends(long endsAtUnixSeconds, int version) =>
        // Vietnam time, as the calendar is written; the last moment of the event belongs to the day before the end.
        _ends.Get(
            (endsAtUnixSeconds, version),
            static k => GameText.Format("season.shop.ends", new TextArg(
                "date",
                DateTimeOffset.FromUnixTimeSeconds(k.Ends - 1L).ToOffset(SeasonCalendar.VietnamOffset).ToString("dd/MM", CultureInfo.InvariantCulture))));

    /// <summary>The name of the item on a row.</summary>
    public string Name(SyncedItemCatalog items, int row, uint itemId, int version) =>
        _names[row].Get((items, itemId, version), static k => k.Items.GetDisplayName(k.Item));

    /// <summary>The price on a row.</summary>
    public string Price(SyncedItemCatalog items, Festival festival, int row, int tokens, int version) =>
        _prices[row].Get(
            (items, festival.TokenItemId, tokens, version),
            static k => GameText.Format("season.shop.price", new TextArg("count", k.Price), new TextArg("token", k.Items.GetDisplayName(k.Token))));
}
