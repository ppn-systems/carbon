// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Economy.Serialization;
using Carbon.Items.Definitions;
using Carbon.Items.Tower;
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

    /// <summary>Gets what <paramref name="floor"/> pays when it is passed for the first time.</summary>
    public TowerPay PayOf(int floor)
    {
        TowerHeight height = this.HeightOf(floor);
        if (!TowerRules.IsBossFloor(floor))
        {
            return new TowerPay(height.Gold, []);
        }

        TowerReward bag = new(height.Bag, 1);
        return new TowerPay(height.Gold + height.ChestGold, TowerRules.HasSureGem(floor) ? [bag, new TowerReward(height.GemBag, 1)] : [bag]);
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
        return new TowerHeight(
            entry.FromFloor, entry.Monsters, entry.Escort, entry.Gold, entry.ChestGold, Bag(entry.Bag, items), Bag(entry.GemBag, items));
    }

    private static uint Bag(string code, ItemCatalog items)
    {
        uint id = Item(code, items);
        Require(items.TryGet(id, out ItemCatalogEntry? entry) && entry.BagPlaces > 0, $"'{code}' is not a bag");
        return id;
    }

    private static uint Item(string code, ItemCatalog items) =>
        items.TryGetByCode(code, out ItemCatalogEntry? item)
            ? item.Id
            : throw new InvalidDataException($"tower.json names unknown item '{code}'.");

    private static void Require(bool condition, string rule)
    {
        if (!condition)
        {
            throw new InvalidDataException($"tower.json: {rule}.");
        }
    }
}
