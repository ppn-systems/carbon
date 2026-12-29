// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Carbon.Contracts.Adventures.Fishing;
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

    /// <summary>The tag of an item that goes on a hook, which the client looks for in the bag (ADR-209 D8).</summary>
    public const string BaitTag = "fishing_bait";

    private readonly FishingRod[] _rods;
    private readonly FishSpec[] _fish;
    private readonly FishingBait[] _baits;
    private readonly uint[] _rubbish;
    private readonly float[] _rubbishByTier;
    private readonly FishingSizeEntry _size;

    /// <summary>What a bite is rolled with besides the fish: its size, the baits and the rubbish.</summary>
    private readonly record struct CatchRules(FishingSizeEntry Size, FishingBait[] Baits, uint[] Rubbish, float[] RubbishByTier);

    private FishingTable(
        float castRangeTiles, float reelWindowSeconds, FishingRod[] rods, FishSpec[] fish, FishFightSetup fight, float typicalFightSeconds,
        CatchRules catches)
    {
        (_size, _baits, _rubbish, _rubbishByTier) = catches;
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

    /// <summary>Gets the baits.</summary>
    public ReadOnlySpan<FishingBait> Baits => _baits;

    /// <summary>Gets the item ids of the rubbish.</summary>
    public ReadOnlySpan<uint> Rubbish => _rubbish;

    /// <summary>Gets how often rubbish comes up in water this deep on this rod.</summary>
    public float RubbishChance(WaterDepthTier tier, in FishingRod rod) => _rubbishByTier[(int)tier] * rod.RubbishScale;

    /// <summary>Rolls what comes up instead of a fish.</summary>
    /// <returns>The item id, or <c>0</c> when it is a fish.</returns>
    public uint RollRubbish(WaterDepthTier tier, in FishingRod rod, ref DeterministicRandom random) =>
        _rubbish.Length == 0 || random.NextFloat() >= this.RubbishChance(tier, in rod)
            ? 0U
            : _rubbish[(int)(random.NextFloat() * _rubbish.Length) % _rubbish.Length];

    /// <summary>Rolls the weight of a fish: its size by the rod and the bait, then evenly within that size.</summary>
    public FishSize RollWeight(in FishSpec fish, in FishingRod rod, in FishingBait bait, ref DeterministicRandom random, out int grams)
    {
        FishSize size = rod.Sizes.With(in bait).Draw(random.NextFloat());
        (float from, float to) = size switch
        {
            FishSize.Common => (_size.Common, _size.Large),
            FishSize.Large => (_size.Large, _size.Giant),
            FishSize.Giant => (_size.Giant, 1f),
            FishSize.None or FishSize.Small or _ => (0f, _size.Common),
        };

        grams = fish.MinGrams + (int)(float.Lerp(from, to, random.NextFloat()) * (fish.MaxGrams - fish.MinGrams));
        return size;
    }

    /// <summary>Gets the fish as it fights at this weight: heavier is harder, and a giant much harder (ADR-209 D3).</summary>
    public FishSpec Weighed(in FishSpec fish, FishSize size, int grams)
    {
        float share = fish.MaxGrams > fish.MinGrams ? (float)(grams - fish.MinGrams) / (fish.MaxGrams - fish.MinGrams) : 0f;
        int added = (int)MathF.Round(share * _size.DifficultyAtGreatest) + (size == FishSize.Giant ? _size.GiantDifficulty : 0);
        return fish with { Difficulty = Math.Min(100, fish.Difficulty + added) };
    }

    /// <summary>Finds the bait with this item id.</summary>
    public bool TryGetBait(uint itemId, out FishingBait bait)
    {
        for (int i = 0; i < _baits.Length; i++)
        {
            if (_baits[i].ItemId == itemId)
            {
                bait = _baits[i];
                return true;
            }
        }

        bait = FishingBait.None;
        return false;
    }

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
    /// <paramref name="baitWaitMultiplier"/> for the bait on the hook and by
    /// <paramref name="rainWaitMultiplier"/> for a fisher the rain falls on (ADR-091 D3).
    /// </summary>
    public static ulong RollWaitTicks(
        in FishingRod rod, bool inRain, float rainWaitMultiplier, ushort tickRate, ref DeterministicRandom random, float baitWaitMultiplier = 1f)
    {
        float seconds = (rod.MinWaitSeconds + (random.NextFloat() * (rod.MaxWaitSeconds - rod.MinWaitSeconds))) * baitWaitMultiplier;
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

    /// <summary>Gets the weight a fish is rolled with: <paramref name="rareBoost"/> raises the rare ones.</summary>
    public static int BiteWeight(in FishSpec fish, float rareBoost) =>
        rareBoost == 1f ? fish.Weight : (int)(fish.Weight * (fish.IsRare ? rareBoost * 100f : 100f));

    /// <summary>Rolls the fish that bit, weighted over those that can, without allocating.</summary>
    /// <returns>The fish item id, or <c>0</c> when nothing lives there.</returns>
    public uint RollFish(WaterDepthTier tier, int hour, BiomeKind biome, int rodRank, ref DeterministicRandom random, float rareBoost = 1f)
    {
        int total = 0;
        for (int i = 0; i < _fish.Length; i++)
        {
            if (_fish[i].Bites(tier, hour, biome, rodRank))
            {
                total += BiteWeight(in _fish[i], rareBoost);
            }
        }

        if (total == 0)
        {
            return 0U;
        }

        WeightedPick pick = WeightedPick.Draw(total, ref random);
        for (int i = 0; i < _fish.Length; i++)
        {
            if (_fish[i].Bites(tier, hour, biome, rodRank) && pick.Takes(BiteWeight(in _fish[i], rareBoost)))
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
            IReadOnlyList<int> sizes = entry.Sizes ?? [];
            Require(sizes.Count == 4 && sizes[0] > 0 && sizes[1] >= 0 && sizes[2] >= 0 && sizes[3] >= 0, $"rod '{entry.Item}' needs four sizes, small above 0");
            Require(entry.Rubbish is >= 0f and <= 2f, $"rod '{entry.Item}' needs a rubbish scale of 0..2");
            rods[i] = new FishingRod(
                item.Id, i, entry.MinWaitSeconds, entry.MaxWaitSeconds, (int)(entry.Zone * FishFightRule.Track),
                new FishSizeShares(sizes[0], sizes[1], sizes[2], sizes[3]), entry.Rubbish);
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
            Require(entry.MinGrams > 0 && entry.MaxGrams > entry.MinGrams, $"fish '{entry.Item}' needs 0 < minGrams < maxGrams");
            fish[i] = new FishSpec(
                item.Id, entry.Weight, tierMask, entry.FromHour, entry.ToHour, biomeMask, rank, entry.Difficulty, temperament,
                entry.MinGrams, entry.MaxGrams, item.Rarity >= ItemRarity.Rare);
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
        FishingSizeEntry size = document.Size ?? new FishingSizeEntry();
        Require(
            size.Common > 0f && size.Common < size.Large && size.Large < size.Giant && size.Giant < 1f,
            "size needs 0 < common < large < giant < 1");
        Require(size.DifficultyAtGreatest is >= 0 and <= 100 && size.GiantDifficulty is >= 0 and <= 100, "size needs difficulties of 0..100");
        (uint[] rubbish, float[] rubbishByTier) = CompileRubbish(document.Rubbish ?? new FishingRubbishEntry(), items, seen);
        return new FishingTable(
            document.CastRangeTiles, document.ReelWindowSeconds, rods, fish, CompileFight(fight), fight.TypicalSeconds,
            new CatchRules(size, CompileBaits(document.Bait ?? [], items), rubbish, rubbishByTier));
    }

    private static (uint[] Items, float[] ByTier) CompileRubbish(FishingRubbishEntry entry, ItemCatalog items, HashSet<uint> fish)
    {
        float[] byTier = new float[(int)WaterDepthTier.Abyss + 1];
        foreach ((string name, float chance) in entry.Chance ?? new Dictionary<string, float>())
        {
            Require(
                Enum.TryParse(name, ignoreCase: false, out WaterDepthTier tier) && tier is > WaterDepthTier.Dry and <= WaterDepthTier.Abyss,
                $"rubbish names unknown water tier '{name}'");
            Require(chance is >= 0f and <= 0.5f, "rubbish needs a chance of 0..0.5");
            byTier[(int)Enum.Parse<WaterDepthTier>(name)] = chance;
        }

        IReadOnlyList<string> codes = entry.Items ?? [];
        uint[] rubbish = new uint[codes.Count];
        for (int i = 0; i < rubbish.Length; i++)
        {
            rubbish[i] = Resolve(items, codes[i]).Id;
            Require(!fish.Contains(rubbish[i]), $"'{codes[i]}' is both fish and rubbish");
        }

        return (rubbish, byTier);
    }

    private static FishingBait[] CompileBaits(IReadOnlyList<FishingBaitEntry> entries, ItemCatalog items)
    {
        FishingBait[] baits = new FishingBait[entries.Count];
        for (int i = 0; i < baits.Length; i++)
        {
            FishingBaitEntry entry = entries[i];
            ItemCatalogEntry item = Resolve(items, entry.Item);
            Require(ConsumableRules.HasTag(item, BaitTag), $"bait '{entry.Item}' lacks the tag '{BaitTag}'");
            Require(entry.WaitMultiplier is >= 0.25f and <= 1f, $"bait '{entry.Item}' needs a waitMultiplier of 0.25..1");
            Require(entry.RareBoost is >= 1f and <= 5f, $"bait '{entry.Item}' needs a rareBoost of 1..5");
            Require(entry.ZoneBonus is >= 0f and <= 0.2f, $"bait '{entry.Item}' needs a zoneBonus of 0..0.2");
            IReadOnlyList<float> boost = entry.SizeBoost is { Count: > 0 } given ? given : [1f, 1f, 1f, 1f];
            Require(boost.Count == 4 && boost[0] > 0f && boost[1] >= 0f && boost[2] >= 0f && boost[3] >= 0f, $"bait '{entry.Item}' needs four size boosts");
            baits[i] = new FishingBait(
                item.Id, entry.WaitMultiplier, entry.RareBoost, (int)(entry.ZoneBonus * FishFightRule.Track), boost[0], boost[1], boost[2], boost[3]);
        }

        return baits;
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
