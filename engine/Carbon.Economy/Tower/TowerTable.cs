// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Economy.Serialization;
using Carbon.Items.Definitions;
using Carbon.Items.Tower;
using Carbon.Primitives.Random;
using Carbon.Primitives.Validation;

namespace Carbon.Economy.Tower;

/// <summary>
/// The validated, immutable server-only tower compiled from <c>resources/config/tower.json</c> (ADR-095 D6, ADR-225): it
/// tells the level, band, growth and pay of any floor.
/// </summary>
public sealed class TowerTable
{
    /// <summary>Server-only config file name.</summary>
    public const string FileName = "tower.json";

    /// <summary>The most things one floor can pay, gold aside.</summary>
    public const int MostRewards = 8;

    private readonly TowerBand[] _bands;
    private readonly TowerHeight[] _heights;

    private TowerTable(TowerDocument document, TowerBand[] bands, TowerHeight[] heights)
    {
        this.FloorSeconds = document.FloorSeconds;
        this.BreakSeconds = document.BreakSeconds;
        this.ReconnectSeconds = document.ReconnectSeconds;
        this.TopLevel = document.TopLevel;
        this.Growth = document.Growth;
        this.Monster = new TowerStrength(document.Monster.Health, document.Monster.Damage);
        this.Boss = new TowerStrength(document.Boss.Health, document.Boss.Damage);
        _bands = bands;
        _heights = heights;
    }

    /// <summary>Gets the time limit of one floor.</summary>
    public int FloorSeconds { get; }

    /// <summary>Gets the rest between floors.</summary>
    public int BreakSeconds { get; }

    /// <summary>Gets how long a disconnected climber may stay away.</summary>
    public int ReconnectSeconds { get; }

    /// <summary>Gets the highest level the monster curves are followed to.</summary>
    public int TopLevel { get; }

    /// <summary>Gets the share health and damage grow by with every floor above <see cref="TopLevel"/>.</summary>
    public float Growth { get; }

    /// <summary>Gets what every monster of a floor starts from.</summary>
    public TowerStrength Monster { get; }

    /// <summary>Gets what every boss starts from.</summary>
    public TowerStrength Boss { get; }

    /// <summary>Gets the bands, lowest first.</summary>
    public IReadOnlyList<TowerBand> Bands => _bands;

    /// <summary>Gets what changes with the height, lowest first.</summary>
    public IReadOnlyList<TowerHeight> Heights => _heights;

    /// <summary>Gets the band of a floor.</summary>
    public TowerBand BandOf(int floor)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(floor, 1);
        return _bands[(floor - 1) / TowerRules.ChestFloors % _bands.Length];
    }

    /// <summary>Gets what holds at the height of a floor.</summary>
    public TowerHeight HeightOf(int floor)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(floor, 1);
        int i = _heights.Length - 1;
        while (i > 0 && _heights[i].FromFloor > floor)
        {
            i--;
        }

        return _heights[i];
    }

    /// <summary>Gets the level the monster curves are read at on a floor.</summary>
    public int CurveLevelOf(int floor) => Math.Min(TowerRules.LevelOf(floor), this.TopLevel);

    /// <summary>Gets what health and damage are multiplied by on a floor above <see cref="TopLevel"/>; 1 below it.</summary>
    public float GrowthOf(int floor) => 1f + (this.Growth * Math.Max(0, TowerRules.LevelOf(floor) - this.TopLevel));

    /// <summary>
    /// Gets what a species' health or damage is multiplied by, so that every monster of a floor starts from
    /// <paramref name="reference"/> and follows the floor: along the curve up to <see cref="TopLevel"/>, by
    /// <see cref="Growth"/> above it.
    /// </summary>
    /// <param name="floor">The floor.</param>
    /// <param name="reference">Health or damage every monster of this kind starts from.</param>
    /// <param name="own">The species' own health or damage.</param>
    /// <param name="curveAtCurveLevel">The curve at <see cref="CurveLevelOf"/>.</param>
    /// <param name="curveAtLevel">The curve at the monster's level, which the spawner applies.</param>
    public float ScaleOf(int floor, float reference, float own, float curveAtCurveLevel, float curveAtLevel) =>
        reference / own * (curveAtCurveLevel / curveAtLevel) * this.GrowthOf(floor);

    /// <summary>Rolls what <paramref name="floor"/> pays when it is passed for the first time.</summary>
    /// <param name="floor">The floor.</param>
    /// <param name="random">A stream of this character and floor alone, so the same pay comes every time.</param>
    public TowerPay Roll(int floor, ref DeterministicRandom random)
    {
        TowerHeight height = this.HeightOf(floor);
        long gold = height.Gold;
        List<TowerReward> items = new(MostRewards);
        if (!TowerRules.IsBossFloor(floor))
        {
            return new TowerPay(gold, items);
        }

        gold += height.ChestGold;
        int total = 0;
        foreach (TowerLoot loot in height.Chest)
        {
            total += loot.Weight;
        }

        if (TowerRules.HasSureGem(floor))
        {
            Add(items, height.SureGems[random.NextInt(0, height.SureGems.Count)], 1);
        }

        for (int pick = 0; pick < height.Picks; pick++)
        {
            int at = random.NextInt(0, total);
            foreach (TowerLoot loot in height.Chest)
            {
                at -= loot.Weight;
                if (at < 0)
                {
                    uint item = loot.Items[random.NextInt(0, loot.Items.Count)];
                    Add(items, item, random.NextInt(loot.Min, loot.Max + 1));
                    break;
                }
            }
        }

        return new TowerPay(gold, items);
    }

    /// <summary>Parses, validates and compiles a <c>tower.json</c> document against <paramref name="items"/>.</summary>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or inconsistent.</exception>
    public static TowerTable LoadFromJson(string json, ItemCatalog items)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        ArgumentNullException.ThrowIfNull(items);

        TowerDocument document = RuleDocumentReader.Read(json, EconomyJsonContext.Default.TowerDocument, "tower.json");

        Require(document.Version == 1, "version must be 1");
        Require(document.FloorSeconds > 0 && document.BreakSeconds >= 0 && document.ReconnectSeconds > 0, "times must be positive");
        Require(document.TopLevel is >= 5 and <= 1000, "topLevel must be 5 to 1000");
        Require(document.Growth is > 0f and <= 0.1f, "growth must be above 0 and at most 0.1");
        Require(document.Monster is { Health: > 0f, Damage: > 0f } && document.Boss is { Health: > 0f, Damage: > 0f }, "monster and boss need health and damage");
        Require(document.Bands.Count > 0, "there must be a band");
        Require(document.Heights.Count > 0 && document.Heights[0].FromFloor == 1, "the first height starts at floor 1");

        TowerBand[] bands = new TowerBand[document.Bands.Count];
        for (int i = 0; i < bands.Length; i++)
        {
            TowerBandEntry entry = document.Bands[i];
            Require(entry.Monsters.Count > 0 && !string.IsNullOrWhiteSpace(entry.Boss), $"band {i} needs monsters and a boss");
            bands[i] = new TowerBand([.. entry.Monsters], entry.Boss);
        }

        TowerHeight[] heights = new TowerHeight[document.Heights.Count];
        for (int i = 0; i < heights.Length; i++)
        {
            heights[i] = CompileHeight(document.Heights[i], i == 0 ? null : heights[i - 1], items);
        }

        return new TowerTable(document, bands, heights);
    }

    // A higher height never raises fewer monsters, so no floor is easier. That none pays less for sure is checked by the
    // tests, not here.
    private static TowerHeight CompileHeight(TowerHeightEntry entry, TowerHeight? below, ItemCatalog items)
    {
        string at = $"height from floor {entry.FromFloor}";
        Require(below is null || entry.FromFloor > below.FromFloor, $"{at} must start above the one before");
        Require(entry.Monsters is > 0 and <= 15 && entry.Escort is >= 0 and <= 10, $"{at} needs 1 to 15 monsters and 0 to 10 beside a boss");
        Require(below is null || (entry.Monsters >= below.Monsters && entry.Escort >= below.Escort), $"{at} has fewer monsters than below");
        Require(entry.Gold >= 0 && entry.ChestGold >= 0 && entry.Gold + entry.ChestGold <= int.MaxValue, $"{at} needs gold of at least 0");
        Require(entry.Picks is >= 1 and < MostRewards, $"{at} draws 1 to {MostRewards - 1} things");
        Require(entry.Chest.Count > 0 && entry.GemKinds.Count > 0, $"{at} needs a chest and gem kinds");

        TowerLoot[] chest = new TowerLoot[entry.Chest.Count];
        for (int i = 0; i < chest.Length; i++)
        {
            TowerLootEntry line = entry.Chest[i];
            Require(line.Weight > 0 && line.Min is > 0 && line.Max >= line.Min && line.Max <= 99, $"{at} line {i} needs a weight and a stack of 1 to 99");
            Require((line.Gem > 0) != (line.Item.Length > 0), $"{at} line {i} names an item or a gem level");
            chest[i] = new TowerLoot(
                line.Gem > 0 ? Gems(entry.GemKinds, line.Gem, items) : [Item(line.Item, items)], line.Min, line.Max, line.Weight);
        }

        return new TowerHeight(
            entry.FromFloor, entry.Monsters, entry.Escort, entry.Gold, entry.ChestGold, entry.Picks,
            Gems(entry.GemKinds, entry.SureGemLevel, items), chest);
    }

    // A gem of a kind and level is the item kind_level (gems.json).
    private static uint[] Gems(IReadOnlyList<string> kinds, int level, ItemCatalog items)
    {
        uint[] gems = new uint[kinds.Count];
        for (int i = 0; i < gems.Length; i++)
        {
            gems[i] = Item($"{kinds[i]}_{level}", items);
        }

        return gems;
    }

    private static uint Item(string code, ItemCatalog items) =>
        items.TryGetByCode(code, out ItemCatalogEntry? item)
            ? item.Id
            : throw new InvalidDataException($"tower.json names unknown item '{code}'.");

    private static void Add(List<TowerReward> items, uint item, int count)
    {
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].ItemId == item)
            {
                items[i] = items[i] with { Count = items[i].Count + count };
                return;
            }
        }

        items.Add(new TowerReward(item, count));
    }

    private static void Require(bool condition, string rule)
    {
        if (!condition)
        {
            throw new InvalidDataException($"tower.json: {rule}.");
        }
    }
}
