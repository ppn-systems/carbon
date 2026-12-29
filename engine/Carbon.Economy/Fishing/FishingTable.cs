// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Carbon.Economy.Serialization;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Hydrology;
using Carbon.Primitives.Random;
using Carbon.Primitives.Validation;
using Carbon.Primitives.Time;
using Carbon.Simulation.Fishing;

namespace Carbon.Economy.Fishing;

/// <summary>
/// The validated, immutable server-only fishing table compiled from <c>resources/config/fishing.json</c> (ADR-083).
/// Lives in <c>Carbon.Economy</c>, which the client never loads, and is never served over config sync.
/// </summary>
public sealed class FishingTable
{
    /// <summary>Server-only config file name.</summary>
    public const string FileName = "fishing.json";

    private readonly FishingRod[] _rods;
    private readonly FishSpec[] _fish;

    private FishingTable(float castRangeTiles, float reelWindowSeconds, FishingRod[] rods, FishSpec[] fish, FishFightSetup fight, float typicalFightSeconds)
    {
        this.CastRangeTiles = castRangeTiles;
        this.ReelWindowSeconds = reelWindowSeconds;
        _rods = rods;
        _fish = fish;
        this.FightRules = fight;
        this.TypicalFightSeconds = typicalFightSeconds;
    }

    /// <summary>Gets how far a water tile may be cast at, in tiles.</summary>
    public float CastRangeTiles { get; }

    /// <summary>Gets how long after the bite a reel still lands the fish, in seconds.</summary>
    public float ReelWindowSeconds { get; }

    /// <summary>
    /// Gets what every contest shares: the rates and the pace of the zone. <see cref="FishFightPath"/> adds the zone of the
    /// rod and the moves of the fish.
    /// </summary>
    public FishFightSetup FightRules { get; }

    /// <summary>Gets the seconds a typical contest lasts.</summary>
    public float TypicalFightSeconds { get; }

    /// <summary>Gets the seconds of the shortest contest there can be: the mark never left.</summary>
    public float ShortestFightSeconds =>
        (float)((FishFightRule.Full - this.FightRules.GaugeStart + this.FightRules.Fill - 1) / this.FightRules.Fill) / FishFightRule.StepsPerSecond;

    /// <summary>Gets the rods, worst first.</summary>
    public ReadOnlySpan<FishingRod> Rods => _rods;

    /// <summary>Gets the fish.</summary>
    public ReadOnlySpan<FishSpec> Fish => _fish;

    /// <summary>Finds the rod with this item id.</summary>
    public bool TryGetRod(uint itemId, out FishingRod rod)
    {
        for (int i = 0; i < _rods.Length; i++)
        {
            if (_rods[i].ItemId == itemId)
            {
                rod = _rods[i];
                return true;
            }
        }

        rod = default;
        return false;
    }

    /// <summary>Finds the fish with this item id.</summary>
    public bool TryGetFish(uint itemId, out FishSpec fish)
    {
        for (int i = 0; i < _fish.Length; i++)
        {
            if (_fish[i].ItemId == itemId)
            {
                fish = _fish[i];
                return true;
            }
        }

        fish = default;
        return false;
    }

    /// <summary>Whether a float at <paramref name="target"/> is within cast range of a fisher at <paramref name="fisher"/>.</summary>
    public bool IsInReach(Vector2 fisher, Vector2 target, float tileSize)
    {
        float reach = this.CastRangeTiles * tileSize;
        return Vector2.DistanceSquared(fisher, target) <= reach * reach;
    }

    /// <summary>
    /// Rolls how many ticks a cast waits for its bite: uniformly within the rod's range, and scaled by
    /// <paramref name="rainWaitMultiplier"/> for a fisher the rain falls on (ADR-091 D3).
    /// </summary>
    public static ulong RollWaitTicks(in FishingRod rod, bool inRain, float rainWaitMultiplier, ushort tickRate, ref DeterministicRandom random)
    {
        float seconds = rod.MinWaitSeconds + (random.NextFloat() * (rod.MaxWaitSeconds - rod.MinWaitSeconds));
        if (inRain)
        {
            seconds *= rainWaitMultiplier;
        }

        return (ulong)SimulationTicks.RoundedUp(seconds, tickRate);
    }

    /// <summary>Whether a reel comes too late, this many ticks after the bite. A reel on the window's last tick still lands.</summary>
    public bool IsTooLateToReel(ulong ticksSinceBite, ushort tickRate) => ticksSinceBite > this.ReelWindowTicks(tickRate);

    /// <summary>
    /// Whether the tick ends a bite, this many ticks after it. Commands run before the step, so the tick that closes the
    /// window still takes the reel that arrived for it.
    /// </summary>
    public bool EndsBite(ulong ticksSinceBite, ushort tickRate) => ticksSinceBite >= this.ReelWindowTicks(tickRate);

    /// <summary>Rolls the fish that bit, weighted over those that can, without allocating.</summary>
    /// <returns>The fish item id, or <c>0</c> when nothing lives there.</returns>
    public uint RollFish(WaterDepthTier tier, int hour, BiomeKind biome, int rodRank, ref DeterministicRandom random)
    {
        int total = 0;
        for (int i = 0; i < _fish.Length; i++)
        {
            if (_fish[i].Bites(tier, hour, biome, rodRank))
            {
                total += _fish[i].Weight;
            }
        }

        if (total == 0)
        {
            return 0U;
        }

        WeightedPick pick = WeightedPick.Draw(total, ref random);
        for (int i = 0; i < _fish.Length; i++)
        {
            if (_fish[i].Bites(tier, hour, biome, rodRank) && pick.Takes(_fish[i].Weight))
            {
                return _fish[i].ItemId;
            }
        }

        return 0U;
    }

    private ulong ReelWindowTicks(ushort tickRate) => (ulong)SimulationTicks.Nearest(this.ReelWindowSeconds, tickRate);

    /// <summary>Parses, validates and compiles a <c>fishing.json</c> document against <paramref name="items"/>.</summary>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or inconsistent.</exception>
    public static FishingTable LoadFromJson(string json, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(items);
        FishingDocument document = RuleDocumentReader.Read(json, EconomyJsonContext.Default.FishingDocument, FileName);

        return Compile(document, items);
    }

    /// <summary>Validates and compiles <paramref name="document"/>.</summary>
    /// <exception cref="InvalidDataException">Thrown when the document is inconsistent.</exception>
    public static FishingTable Compile(FishingDocument document, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(items);
        Require(document.Version >= 1, "version must be >= 1");
        Require(document.CastRangeTiles is >= 1f and <= 16f, "castRangeTiles must be 1..16");
        Require(document.ReelWindowSeconds is >= 0.5f and <= 5f, "reelWindowSeconds must be 0.5..5");

        IReadOnlyList<FishingRodEntry> rodEntries = document.Rods ?? [];
        Require(rodEntries.Count > 0, "rods is empty");
        FishingRod[] rods = new FishingRod[rodEntries.Count];
        Dictionary<string, int> rankByCode = new(StringComparer.Ordinal);
        for (int i = 0; i < rodEntries.Count; i++)
        {
            FishingRodEntry entry = rodEntries[i];
            ItemCatalogEntry item = Resolve(items, entry.Item);
            Require((item.Capabilities & ToolCapabilities.Fishing) != 0, $"rod '{entry.Item}' lacks the Fishing capability");
            Require(rankByCode.TryAdd(entry.Item, i), $"rod '{entry.Item}' is listed twice");
            Require(
                entry.MinWaitSeconds >= 1f && entry.MaxWaitSeconds >= entry.MinWaitSeconds && entry.MaxWaitSeconds <= 60f,
                $"rod '{entry.Item}' needs 1 <= minWaitSeconds <= maxWaitSeconds <= 60");
            Require(entry.Zone is >= 0.1f and <= 0.6f, $"rod '{entry.Item}' needs a zone of 0.1..0.6");
            rods[i] = new FishingRod(item.Id, i, entry.MinWaitSeconds, entry.MaxWaitSeconds, (int)(entry.Zone * FishFightRule.Track));
        }

        IReadOnlyList<FishingFishEntry> fishEntries = document.Fish ?? [];
        FishSpec[] fish = new FishSpec[fishEntries.Count];
        HashSet<uint> seen = [];
        for (int i = 0; i < fishEntries.Count; i++)
        {
            FishingFishEntry entry = fishEntries[i];
            ItemCatalogEntry item = Resolve(items, entry.Item);
            Require(seen.Add(item.Id), $"fish '{entry.Item}' is listed twice");
            Require(entry.Weight is > 0 and <= 100_000, $"fish '{entry.Item}' needs a weight of 1..100000");
            Require(
                entry.FromHour is >= 0 and <= 23 && entry.ToHour is >= 1 and <= 24 && entry.FromHour != entry.ToHour,
                $"fish '{entry.Item}' needs fromHour 0..23 and a different toHour 1..24");
            Require(rankByCode.TryGetValue(entry.MinRod ?? string.Empty, out int rank), $"fish '{entry.Item}' names unknown rod '{entry.MinRod}'");

            int tierMask = 0;
            foreach (string name in entry.Tiers ?? [])
            {
                Require(
                    Enum.TryParse(name, ignoreCase: false, out WaterDepthTier tier) && tier is > WaterDepthTier.Dry and <= WaterDepthTier.Abyss,
                    $"fish '{entry.Item}' names unknown water tier '{name}'");
                tierMask |= 1 << (int)Enum.Parse<WaterDepthTier>(name);
            }

            Require(tierMask != 0, $"fish '{entry.Item}' has no water tier");
            int biomeMask = 0;
            foreach (string name in entry.Biomes ?? [])
            {
                Require(Enum.TryParse(name, ignoreCase: false, out BiomeKind _), $"fish '{entry.Item}' names unknown biome '{name}'");
                biomeMask |= 1 << (int)Enum.Parse<BiomeKind>(name);
            }

            Require(entry.Difficulty is >= 1 and <= 100, $"fish '{entry.Item}' needs a difficulty of 1..100");
            Require(
                Enum.TryParse(entry.Temperament, ignoreCase: true, out FishTemperament temperament) && Enum.IsDefined(temperament),
                $"fish '{entry.Item}' names unknown temperament '{entry.Temperament}'");
            fish[i] = new FishSpec(item.Id, entry.Weight, tierMask, entry.FromHour, entry.ToHour, biomeMask, rank, entry.Difficulty, temperament);
        }

        // Every water tier has something for the worst rod at every hour, whatever the biome.
        for (WaterDepthTier tier = WaterDepthTier.Shore; tier <= WaterDepthTier.Abyss; tier++)
        {
            for (int hour = 0; hour < 24; hour++)
            {
                bool covered = false;
                for (int i = 0; i < fish.Length && !covered; i++)
                {
                    covered = fish[i].BiomeMask == 0 && fish[i].Bites(tier, hour, BiomeKind.LushPlains, 0);
                }

                Require(covered, $"no fish bites in {tier} water at hour {hour} on the first rod in every biome");
            }
        }

        FishingFightEntry fight = document.Fight ?? new FishingFightEntry();
        return new FishingTable(
            document.CastRangeTiles, document.ReelWindowSeconds, rods, fish, CompileFight(fight), fight.TypicalSeconds);
    }

    private static FishFightSetup CompileFight(FishingFightEntry fight)
    {
        const float Step = FishFightRule.StepsPerSecond;
        Require(fight.GaugeStart is >= 0.1f and <= 0.9f, "fight.gaugeStart must be 0.1..0.9");
        Require(fight.FillSeconds is >= 1f and <= 30f, "fight.fillSeconds must be 1..30");
        Require(fight.DrainSeconds is >= 1f and <= 30f, "fight.drainSeconds must be 1..30");
        Require(fight.GraceSeconds is >= 0f and <= 5f, "fight.graceSeconds must be 0..5");
        Require(fight.LongestSeconds is >= 10f and <= 60f, "fight.longestSeconds must be 10..60");
        Require(
            fight.TypicalSeconds >= (1f - fight.GaugeStart) * fight.FillSeconds && fight.TypicalSeconds <= fight.LongestSeconds,
            "fight.typicalSeconds must lie between the shortest and the longest contest");
        Require(fight.Rise is >= 0.5f and <= 20f && fight.Fall is >= 0.5f and <= 20f, "fight.rise and fight.fall must be 0.5..20");
        Require(fight.TopSpeed is >= 0.2f and <= 5f, "fight.topSpeed must be 0.2..5");
        Require(fight.Bounce is >= 0f and <= 0.9f, "fight.bounce must be 0..0.9");

        return new FishFightSetup
        {
            ZoneSize = 0,
            MarkStart = 0,
            GaugeStart = (int)(fight.GaugeStart * FishFightRule.Full),
            Fill = (int)MathF.Round(FishFightRule.Full / (fight.FillSeconds * Step)),
            Drain = (int)MathF.Round(FishFightRule.Full / (fight.DrainSeconds * Step)),
            GraceSteps = (int)MathF.Round(fight.GraceSeconds * Step),
            MaxSteps = (int)MathF.Round(fight.LongestSeconds * Step),
            Rise = (int)MathF.Round(fight.Rise * FishFightRule.Track / (Step * Step)),
            Fall = (int)MathF.Round(fight.Fall * FishFightRule.Track / (Step * Step)),
            TopSpeed = (int)MathF.Round(fight.TopSpeed * FishFightRule.Track / Step),
            Bounce = (int)MathF.Round(fight.Bounce * 1000f),
            Moves = default,
        };
    }

    private static ItemCatalogEntry Resolve(ItemCatalog items, string? code) =>
        items.TryGetByCode(code ?? string.Empty, out ItemCatalogEntry? item)
            ? item
            : throw new InvalidDataException($"{FileName} names unknown item '{code}'.");

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidDataException($"{FileName}: {problem}.");
        }
    }
}
