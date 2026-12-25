// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Carbon.Economy.Serialization;
using Carbon.Economy.Vendor;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Primitives.Random;

namespace Carbon.Economy.WorldBoss;

/// <summary>The validated server-only world boss table compiled from <c>resources/config/world_boss.json</c> (ADR-102).</summary>
public sealed class WorldBossTable
{
    /// <summary>Server-only config file name.</summary>
    public const string FileName = "world_boss.json";

    private readonly uint[] _speciesMaterials;
    private readonly uint[][] _bandItems;
    private readonly uint[] _speciesSignatures;

    private WorldBossTable(WorldBossDocument document, uint[] speciesMaterials, uint[] speciesSignatures, uint[][] bandItems)
    {
        _speciesSignatures = speciesSignatures;
        this.Settings = document;
        _speciesMaterials = speciesMaterials;
        _bandItems = bandItems;
    }

    /// <summary>Gets the tunables.</summary>
    public WorldBossDocument Settings { get; }

    /// <summary>Parses, validates and compiles the document against <paramref name="items"/>.</summary>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or inconsistent.</exception>
    public static WorldBossTable LoadFromJson(string json, ItemCatalog items)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        ArgumentNullException.ThrowIfNull(items);

        WorldBossDocument document;
        try
        {
            document = JsonSerializer.Deserialize(json, EconomyJsonContext.Default.WorldBossDocument)
                ?? throw new InvalidDataException("world_boss.json is empty.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"world_boss.json is not valid: {ex.Message}", ex);
        }

        Require(document.PeriodSeconds > 0 && document.AnnounceSeconds > 0 && document.DurationSeconds > 0, "the times must be positive");
        Require(document.AnnounceSeconds + document.DurationSeconds < document.PeriodSeconds, "a turn must end before the next is announced");
        Require(document.MinSpawnTiles > 0 && document.MaxSpawnTiles > document.MinSpawnTiles, "the spawn ring is empty");
        Require(document.VillageMarginTiles >= 0 && document.StructureClearanceTiles >= 0 && document.LeashTiles > 0 && document.NearTiles > 0, "a distance is out of range");
        Require(document.MinLevel >= 1 && document.MaxLevel >= document.MinLevel, "the level range is empty");
        Require(document.HealthMultiplier > 0f && document.HealthPerExtraPlayer >= 0f && document.MaxScaledPlayers >= 1, "the health rule is out of range");
        Require(document.QualifyDamageFraction is > 0f and <= 1f && document.QualifyHits > 0 && document.QualifyNearSeconds >= 0, "the qualify rule is out of range");
        Require(document.OfflineClaimSeconds >= 0 && document.ResultSeconds > 0, "a wait is out of range");
        Require(document.RewardHuntingHours > 0f && document.MaterialShare is >= 0f and <= 1f && document.BossMaterialChance is >= 0f and <= 1f, "the reward rule is out of range");
        Require(document.SignatureChance is >= 0f and <= 1f, "signatureChance is out of range");
        Require(document.Species.Count >= 3, "at least three species are needed so none repeats");
        Require(document.Materials.Count > 0 && document.Materials[0].MinStage <= 1, "the material bands must start at stage 1");

        uint[] speciesMaterials = new uint[document.Species.Count];
        uint[] speciesSignatures = new uint[document.Species.Count];
        HashSet<string> seen = new(StringComparer.Ordinal);
        for (int i = 0; i < speciesMaterials.Length; i++)
        {
            Require(seen.Add(document.Species[i].Monster), "a species is listed twice");
            speciesMaterials[i] = Resolve(items, document.Species[i].Material);
            speciesSignatures[i] = Resolve(items, document.Species[i].Signature);
        }

        uint[][] bandItems = new uint[document.Materials.Count][];
        for (int i = 0; i < bandItems.Length; i++)
        {
            WorldBossMaterialBand band = document.Materials[i];
            Require(band.Items.Count > 0 && (i == 0 || band.MinStage > document.Materials[i - 1].MinStage), "a material band is empty or out of order");
            bandItems[i] = new uint[band.Items.Count];
            for (int j = 0; j < band.Items.Count; j++)
            {
                bandItems[i][j] = Resolve(items, band.Items[j]);
            }
        }

        return new WorldBossTable(document, speciesMaterials, speciesSignatures, bandItems);
    }

    /// <summary>The most gold <see cref="Roll"/> gives for <paramref name="budget"/>, whatever it draws.</summary>
    public static long MostGold(double budget) => (long)Math.Ceiling(Math.Max(0d, budget));

    /// <summary>
    /// Rolls the share of a player of <paramref name="stage"/>. Its expected vendor value is <paramref name="budget"/> gold:
    /// the chances of the species material and signature piece are paid for out of it, then one band material, and the rest is gold.
    /// </summary>
    public WorldBossReward Roll(int species, int stage, double budget, PriceBook prices, ref DeterministicRandom random)
    {
        ArgumentNullException.ThrowIfNull(prices);
        uint special = _speciesMaterials[species];
        uint signature = _speciesSignatures[species];
        double rest = Math.Max(0d, budget -
            (this.Settings.BossMaterialChance * prices.GetSellPrice(special)) -
            (this.Settings.SignatureChance * prices.GetSellPrice(signature)));
        uint rolled = random.NextFloat() < this.Settings.BossMaterialChance ? special : 0U;

        int band = 0;
        while (band + 1 < _bandItems.Length && this.Settings.Materials[band + 1].MinStage <= stage)
        {
            band++;
        }

        uint material = _bandItems[band][random.NextInt(0, _bandItems[band].Length)];
        long price = prices.GetSellPrice(material);
        int count = price <= 0L ? 0 : (int)Math.Min(999d, Math.Floor(rest * this.Settings.MaterialShare / price));
        long gold = (long)Math.Round(rest - (count * (double)price));
        uint piece = random.NextFloat() < this.Settings.SignatureChance ? signature : 0U;
        return new WorldBossReward(gold, count > 0 ? material : 0U, count, rolled, piece);
    }

    private static uint Resolve(ItemCatalog items, string code) =>
        items.TryGetByCode(code, out ItemCatalogEntry? entry) && entry is not null
            ? entry.Id
            : throw new InvalidDataException($"world_boss.json names unknown item '{code}'.");

    private static void Require(bool ok, string rule)
    {
        if (!ok)
        {
            throw new InvalidDataException($"world_boss.json: {rule}.");
        }
    }
}
