// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Immutable;
using System.IO;
using System.Reflection;
using System.Text.Json;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;

namespace Carbon.Economy.Seasons;

/// <summary>The validated <c>festival.json</c>: what each season sells and shows. Shared by the server and the client.</summary>
public sealed class FestivalCatalog
{
    /// <summary>Synced config document name.</summary>
    public const string DocumentName = "festival";

    /// <summary>Synced config file name.</summary>
    public const string FileName = DocumentName + ".json";

    private static readonly Lazy<FestivalCatalog> s_embedded = new(LoadShipped);
    private readonly Festival?[] _festivals;

    private FestivalCatalog(Festival?[] festivals, FestivalDocument document)
    {
        _festivals = festivals;
        this.KeeperTileX = document.KeeperTileX;
        this.KeeperTileY = document.KeeperTileY;
        this.FireworkCooldownSeconds = document.FireworkCooldownSeconds;
    }

    /// <summary>Gets the copy built into the assembly, used before the first config sync.</summary>
    public static FestivalCatalog Embedded => s_embedded.Value;

    /// <summary>Gets the Skyhaven tile X of the keeper.</summary>
    public int KeeperTileX { get; }

    /// <summary>Gets the Skyhaven tile Y of the keeper.</summary>
    public int KeeperTileY { get; }

    /// <summary>Gets the pause between one player's fireworks.</summary>
    public float FireworkCooldownSeconds { get; }

    /// <summary>Gets the festival of <paramref name="season"/>, or <see langword="null"/> when it has none.</summary>
    public Festival? Get(SeasonKind season) => (int)season < _festivals.Length ? _festivals[(int)season] : null;

    /// <summary>Parses a <c>festival.json</c> document against the item catalog.</summary>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or names an unknown item.</exception>
    public static FestivalCatalog LoadFromJson(string json, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(items);
        FestivalDocument document;
        try
        {
            document = JsonSerializer.Deserialize(json, SeasonJsonContext.Default.FestivalDocument)
                ?? throw new InvalidDataException("festival.json is empty.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"festival.json is malformed: {ex.Message}", ex);
        }

        if (document.FireworkCooldownSeconds <= 0f)
        {
            throw new InvalidDataException("festival.json needs a positive fireworkCooldownSeconds.");
        }

        Festival?[] festivals = new Festival?[(int)SeasonKind.Christmas + 1];
        foreach (FestivalEntry entry in document.Festivals)
        {
            if (!SeasonCodes.TryParse(entry.Season, out SeasonKind season) || season == SeasonKind.None || festivals[(int)season] is not null)
            {
                throw new InvalidDataException($"festival.json season '{entry.Season}' is unknown or repeated.");
            }

            ImmutableArray<FestivalOffer>.Builder offers = ImmutableArray.CreateBuilder<FestivalOffer>(entry.Offers.Count);
            foreach (FestivalOfferEntry offer in entry.Offers)
            {
                if (offer.Tokens <= 0)
                {
                    throw new InvalidDataException($"festival.json offer '{offer.Item}' needs a positive price.");
                }

                offers.Add(new FestivalOffer(IdOf(items, offer.Item), offer.Tokens));
            }

            festivals[(int)season] = new Festival(season, IdOf(items, entry.Token), entry.CostumeMonster, offers.ToImmutable(), [.. entry.Decorations]);
        }

        return new FestivalCatalog(festivals, document);
    }

    private static uint IdOf(ItemCatalog items, string code) =>
        items.TryGetByCode(code, out ItemCatalogEntry? item) && item is not null
            ? item.Id
            : throw new InvalidDataException($"festival.json names unknown item '{code}'.");

    private static FestivalCatalog LoadShipped()
    {
        Assembly assembly = typeof(FestivalCatalog).Assembly;
        using Stream stream = assembly.GetManifestResourceStream("Carbon.Economy.Seasons.festival.json")
            ?? throw new InvalidOperationException("The embedded festival.json is missing.");
        using StreamReader reader = new(stream);
        return LoadFromJson(reader.ReadToEnd(), ItemRules.LoadShippedDefaults().ItemCatalog);
    }
}
