// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Items.Traders.C2S;
using Carbon.Economy.Config;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;

namespace Carbon.Economy.Trading;

/// <summary>
/// Trader profiles from <c>resources/config/traders.json</c> (server-only, ADR-025). Validation rejects unknown items,
/// bad quantities, and any price variance that could sell an item at or below the vendor's buy-back price, so buying
/// from a trader and selling back can never mint gold (<c>docs/gameplay/economy.md</c> §1).
/// </summary>
public sealed class TraderCatalog
{
    /// <summary>File name of the document.</summary>
    public const string FileName = "traders.json";

    /// <summary>Most stock slots a profile may roll.</summary>
    public const int MaxSlots = BuyItemsFromTrader.MaxPurchases;

    /// <summary>Village style names in <c>VillageStyle</c> order (bit index of <see cref="TraderStockEntry.StyleMask"/>).</summary>
    public static readonly ReadOnlyCollection<string> StyleNames = Array.AsReadOnly(["temperate", "desert", "snow", "swamp"]);

    private readonly Dictionary<string, TraderProfile> _profiles;

    private TraderCatalog(Dictionary<string, TraderProfile> profiles) => _profiles = profiles;

    /// <summary>Gets every profile.</summary>
    public IReadOnlyCollection<TraderProfile> Profiles => _profiles.Values;

    /// <summary>Looks up a profile.</summary>
    public bool TryGet(string id, out TraderProfile profile) => _profiles.TryGetValue(id, out profile!);

    /// <summary>Parses and validates the document.</summary>
    /// <param name="json">The JSON text.</param>
    /// <param name="items">Item catalog (codes and base prices).</param>
    /// <param name="config">Economy tunables (vendor sell ratio).</param>
    /// <returns>The catalog.</returns>
    /// <exception cref="InvalidDataException">The document is malformed or inconsistent.</exception>
    public static TraderCatalog LoadFromJson(string json, ItemCatalog items, EconomyConfig config)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(config);
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            int maxVariance = root.TryGetProperty("maxPriceVariancePercent", out JsonElement mv) ? mv.GetInt32() : 50;

            Dictionary<string, TraderProfile> profiles = new(StringComparer.Ordinal);
            int maxBuyRatioPercent = config.Vendor.SellRatioPercent;
            foreach (JsonElement p in root.GetProperty("profiles").EnumerateArray())
            {
                TraderProfile profile = ParseProfile(p, items, config, maxVariance);
                if (!profiles.TryAdd(profile.Id, profile))
                {
                    throw Fail($"profile '{profile.Id}' is defined more than once.");
                }

                maxBuyRatioPercent = Math.Max(
                    maxBuyRatioPercent, Math.Max(profile.BuyRatioPercent, profile.PremiumBuyRatioPercent));
            }

            // The cheapest roll (list × (100 − variance) %) must stay above the highest buyback ratio: no buy-sell loop mints gold.
            int ceiling = config.Vendor.BuyMarkupPercent - maxBuyRatioPercent - 1;
            if (maxVariance < 0 || maxVariance > ceiling)
            {
                throw Fail($"maxPriceVariancePercent must be within 0..{ceiling} (buy markup minus max buy ratio).");
            }

            return new TraderCatalog(profiles);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            throw Fail(ex.Message, ex);
        }
    }

    private static TraderProfile ParseProfile(JsonElement p, ItemCatalog items, EconomyConfig config, int maxVariance)
    {
        string id = p.GetProperty("id").GetString() ?? string.Empty;
        if (id.Length == 0)
        {
            throw Fail("a profile has no id.");
        }

        int slots = p.GetProperty("slots").GetInt32();
        int variance = p.GetProperty("priceVariancePercent").GetInt32();
        int markup = p.TryGetProperty("priceMarkupPercent", out JsonElement pm) ? pm.GetInt32() : 0;
        int restockMinutes = p.GetProperty("restockMinutes").GetInt32();
        int jitterMinutes = p.TryGetProperty("restockJitterMinutes", out JsonElement j) ? j.GetInt32() : 0;
        int buyRatioPercent = p.TryGetProperty("buyRatioPercent", out JsonElement br)
            ? br.GetInt32()
            : config.Vendor.SellRatioPercent;
        CurrencyKind currency = CurrencyKind.Gold;
        if (p.TryGetProperty("currency", out JsonElement currEl))
        {
            string currRaw = currEl.GetString() ?? string.Empty;
            currency = currRaw.ToLowerInvariant() switch
            {
                "gold" => CurrencyKind.Gold,
                "diamond" => CurrencyKind.Diamond,
                _ => throw Fail($"profile '{id}' has unknown currency '{currRaw}'."),
            };
        }

        if (slots is < 1 or > MaxSlots)
        {
            throw Fail($"profile '{id}' slots must be 1..{MaxSlots}.");
        }

        if (variance < 0 || variance > maxVariance)
        {
            throw Fail($"profile '{id}' priceVariancePercent must be 0..{maxVariance}.");
        }

        if (buyRatioPercent < 0 || buyRatioPercent >= config.Vendor.BuyMarkupPercent)
        {
            throw Fail($"profile '{id}' buyRatioPercent must be within 0..{config.Vendor.BuyMarkupPercent - 1}.");
        }

        int premium = p.TryGetProperty("premiumBuyRatioPercent", out JsonElement pb) ? pb.GetInt32() : 0;
        FrozenSet<uint> premiumItemIds = ParseItemIds(p, id, "premiumItems", items);
        if (premium < 0 || premium >= config.Vendor.BuyMarkupPercent || premium == 0 != (premiumItemIds.Count == 0))
        {
            throw Fail(
                $"profile '{id}' needs premiumItems and a premiumBuyRatioPercent within 1..{config.Vendor.BuyMarkupPercent - 1} together.");
        }

        // A markup only raises prices, so it can never open a buy-sell loop.
        if (markup is < 0 or > 1000)
        {
            throw Fail($"profile '{id}' priceMarkupPercent must be 0..1000.");
        }

        if (restockMinutes is < 1 or > 7 * 24 * 60 || jitterMinutes < 0 || jitterMinutes >= restockMinutes)
        {
            throw Fail($"profile '{id}' needs restockMinutes 1..10080 and 0 <= restockJitterMinutes < restockMinutes.");
        }

        FrozenSet<ItemCategory> acceptCategories = ParseCategories(p, id, "acceptCategories");
        FrozenSet<string> acceptTags = ParseTags(p, id, "acceptTags");
        FrozenSet<string> excludeTags = ParseTags(p, id, "excludeTags");
        FrozenSet<uint> acceptItemIds = ParseItemIds(p, id, "acceptItems", items);
        FrozenSet<uint> excludeItemIds = ParseItemIds(p, id, "excludeItems", items);

        List<TraderStockEntry> entries = [];
        HashSet<uint> seen = [];
        foreach (JsonElement e in p.GetProperty("entries").EnumerateArray())
        {
            string code = e.GetProperty("item").GetString() ?? string.Empty;
            if (!items.TryGetByCode(code, out ItemCatalogEntry? item))
            {
                throw Fail($"profile '{id}' stocks unknown item '{code}'.");
            }

            if (item.BasePrice <= 0)
            {
                throw Fail($"profile '{id}' stocks '{code}', which has no base price.");
            }

            int weight = e.TryGetProperty("weight", out JsonElement w) ? w.GetInt32() : 1;
            int min = e.GetProperty("min").GetInt32();
            int max = e.GetProperty("max").GetInt32();
            long diamondPrice = e.TryGetProperty("diamondPrice", out JsonElement dp) ? dp.GetInt64() : 0L;
            if (weight <= 0 || min < 1 || max < min || max > item.MaxStack * 4)
            {
                throw Fail($"profile '{id}' entry '{code}' needs weight > 0 and 1 <= min <= max <= 4 stacks.");
            }

            if (diamondPrice < 0L || (diamondPrice > 0L && currency != CurrencyKind.Diamond))
            {
                throw Fail($"profile '{id}' entry '{code}' diamondPrice requires a positive value on a diamond-currency trader.");
            }

            if (!seen.Add(item.Id))
            {
                throw Fail($"profile '{id}' lists '{code}' twice.");
            }

            byte mask = 0;
            if (e.TryGetProperty("styles", out JsonElement styles))
            {
                foreach (JsonElement s in styles.EnumerateArray())
                {
                    int index = StyleNames.IndexOf(s.GetString() ?? string.Empty);
                    if (index < 0)
                    {
                        throw Fail($"profile '{id}' entry '{code}' has unknown style '{s.GetString()}'.");
                    }

                    mask |= (byte)(1 << index);
                }
            }

            bool guaranteed = e.TryGetProperty("guaranteed", out JsonElement g) && g.GetBoolean();
            entries.Add(new TraderStockEntry(item.Id, weight, min, max, mask, diamondPrice, guaranteed));
        }

        if (entries.Count < slots)
        {
            throw Fail($"profile '{id}' needs at least {slots} entries to fill its slots.");
        }

        return new TraderProfile
        {
            Id = id,
            Slots = slots,
            PriceVariancePercent = variance,
            PriceMarkupPercent = markup,
            RestockSeconds = restockMinutes * 60,
            RestockJitterSeconds = jitterMinutes * 60,
            Entries = entries.AsReadOnly(),
            BuyRatioPercent = buyRatioPercent,
            PremiumBuyRatioPercent = premium,
            PremiumItemIds = premiumItemIds,
            Currency = currency,
            AcceptCategories = acceptCategories,
            AcceptTags = acceptTags,
            ExcludeTags = excludeTags,
            AcceptItemIds = acceptItemIds,
            ExcludeItemIds = excludeItemIds,
        };
    }

    private static FrozenSet<ItemCategory> ParseCategories(JsonElement profile, string profileId, string propertyName)
    {
        if (!profile.TryGetProperty(propertyName, out JsonElement element))
        {
            return FrozenSet<ItemCategory>.Empty;
        }

        HashSet<ItemCategory> set = [];
        foreach (JsonElement item in element.EnumerateArray())
        {
            string raw = item.GetString() ?? string.Empty;
            if (!Enum.TryParse(raw, ignoreCase: true, out ItemCategory category) || !Enum.IsDefined(category) || category == ItemCategory.None)
            {
                throw Fail($"profile '{profileId}' has unknown category '{raw}' in '{propertyName}'.");
            }

            _ = set.Add(category);
        }

        return set.Count == 0 ? FrozenSet<ItemCategory>.Empty : set.ToFrozenSet();
    }

    private static FrozenSet<string> ParseTags(JsonElement profile, string profileId, string propertyName)
    {
        if (!profile.TryGetProperty(propertyName, out JsonElement element))
        {
            return FrozenSet<string>.Empty;
        }

        HashSet<string> set = new(StringComparer.OrdinalIgnoreCase);
        foreach (JsonElement item in element.EnumerateArray())
        {
            string tag = item.GetString() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(tag))
            {
                throw Fail($"profile '{profileId}' has an empty tag in '{propertyName}'.");
            }

            _ = set.Add(tag);
        }

        return set.Count == 0 ? FrozenSet<string>.Empty : set.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
    }

    private static FrozenSet<uint> ParseItemIds(JsonElement profile, string profileId, string propertyName, ItemCatalog items)
    {
        if (!profile.TryGetProperty(propertyName, out JsonElement element))
        {
            return FrozenSet<uint>.Empty;
        }

        HashSet<uint> set = [];
        foreach (JsonElement entry in element.EnumerateArray())
        {
            string code = entry.GetString() ?? string.Empty;
            if (!items.TryGetByCode(code, out ItemCatalogEntry? item))
            {
                throw Fail($"profile '{profileId}' references unknown item '{code}' in '{propertyName}'.");
            }

            _ = set.Add(item.Id);
        }

        return set.Count == 0 ? FrozenSet<uint>.Empty : set.ToFrozenSet();
    }

    private static InvalidDataException Fail(string message, Exception? inner = null) =>
        new($"{FileName}: {message}", inner);
}
