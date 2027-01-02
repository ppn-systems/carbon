// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using Carbon.Contracts.Entities.Presence;
using Carbon.Economy.Chests;
using Carbon.Economy.Serialization;
using Carbon.Items.Definitions;
using Carbon.Primitives.Random;
using Carbon.Primitives.Validation;

namespace Carbon.Economy.Treasure;

/// <summary>
/// The validated, immutable server-only treasure table compiled from <c>resources/config/treasure.json</c> (ADR-088).
/// </summary>
public sealed class TreasureTable
{
    /// <summary>Server-only config file name.</summary>
    public const string FileName = "treasure.json";

    /// <summary>The most item stacks <see cref="Roll"/> writes.</summary>
    public const int MaxDrops = 10;

    private readonly TreasureMap[] _maps;

    private TreasureTable(TreasureDocument settings, TreasureMap[] maps, MineLootBands mineLoot, GreatRockTable greatRocks)
    {
        this.Settings = settings;
        this.MineLoot = mineLoot;
        this.GreatRocks = greatRocks;
        _maps = maps;
    }

    /// <summary>Gets the validated distances, chances and timings.</summary>
    public TreasureDocument Settings { get; }

    /// <summary>Gets what the chests of the mines roll from.</summary>
    public MineLootBands MineLoot { get; }

    /// <summary>Gets what the great rocks hold.</summary>
    public GreatRockTable GreatRocks { get; }

    /// <summary>Gets the maps, lowest first.</summary>
    public ReadOnlySpan<TreasureMap> Maps => _maps;

    /// <summary>Finds the map with this item id.</summary>
    public bool TryGetMap(uint itemId, out TreasureMap map)
    {
        for (int i = 0; i < _maps.Length; i++)
        {
            if (_maps[i].ItemId == itemId)
            {
                map = _maps[i];
                return true;
            }
        }

        map = null!;
        return false;
    }

    /// <summary>Gets the map of a tier (1-based).</summary>
    public TreasureMap MapOfTier(byte tier) => _maps[Math.Clamp(tier - 1, 0, _maps.Length - 1)];

    /// <summary>Gets the map that sources of a monster stage drop.</summary>
    public TreasureMap MapForLevel(int level)
    {
        TreasureMap map = _maps[0];
        for (int i = 1; i < _maps.Length && level >= _maps[i].MinLevel; i++)
        {
            map = _maps[i];
        }

        return map;
    }

    /// <summary>What a dig this many tiles from the treasure finds (ADR-088 D2).</summary>
    public DigFinding JudgeDig(float tiles) =>
        tiles <= this.Settings.FindRadiusTiles ? DigFinding.Found
        : tiles <= this.Settings.VeryNearTiles ? DigFinding.VeryNear
        : tiles <= this.Settings.NearTiles ? DigFinding.Near
        : DigFinding.Far;

    /// <summary>
    /// Rolls where the circle of a treasure is centred: somewhere the treasure still lies inside, never on its rim.
    /// </summary>
    public (int X, int Y) RollCircleCentre(int treasureX, int treasureY, ref DeterministicRandom random)
    {
        float angle = random.NextFloat() * MathF.Tau;
        float reach = MathF.Sqrt(random.NextFloat()) * (this.Settings.CircleRadiusTiles - 2);
        return (treasureX + (int)MathF.Round(MathF.Cos(angle) * reach), treasureY + (int)MathF.Round(MathF.Sin(angle) * reach));
    }

    /// <summary>Whether a monster of this rank can leave a map at all: an elite or better.</summary>
    public static bool CanCarryMap(MonsterRank rank) => rank >= MonsterRank.Elite;

    /// <summary>Rolls whether the kill of such a monster leaves a map.</summary>
    public bool RollKillMap(MonsterRank rank, ref DeterministicRandom random) =>
        random.NextFloat() < (rank == MonsterRank.Boss ? this.Settings.BossMapChance : this.Settings.EliteMapChance);

    /// <summary>Rolls whether a landed fish comes with a map.</summary>
    public bool RollFishingMap(ref DeterministicRandom random) => random.NextFloat() < this.Settings.FishingMapChance;

    /// <summary>Rolls whether the old chest of a fallen outpost holds a map.</summary>
    public bool RollOutpostChestMap(ref DeterministicRandom random) => random.NextFloat() < this.Settings.OutpostChestMapChance;

    /// <summary>Rolls whether a filled crypt chest holds a map.</summary>
    public bool RollCryptChestMap(ref DeterministicRandom random) => random.NextFloat() < this.Settings.CryptChestMapChance;

    /// <summary>Rolls one treasure. Returns the number of stacks written to <paramref name="drops"/>.</summary>
    public int Roll(TreasureMap map, ref DeterministicRandom random, Span<TreasureDrop> drops, out long gold)
    {
        ArgumentNullException.ThrowIfNull(map);
        gold = map.MinGold + random.NextInt(0, (int)(map.MaxGold - map.MinGold) + 1);
        int total = 0;
        foreach (TreasureMaterial material in map.Materials)
        {
            total += material.Weight;
        }

        int count = 0;
        for (int r = 0; r < map.MaterialRolls; r++)
        {
            WeightedPick pick = WeightedPick.Draw(total, ref random);
            foreach (TreasureMaterial material in map.Materials)
            {
                if (pick.Takes(material.Weight))
                {
                    drops[count++] = new TreasureDrop(material.ItemId, random.NextInt(material.Min, material.Max + 1));
                    break;
                }
            }
        }

        if (random.NextFloat() < map.ScrollChance)
        {
            drops[count++] = new TreasureDrop(map.ScrollItemId, 1);
        }

        if (map.Tier < _maps.Length && random.NextFloat() < map.NextMapChance)
        {
            drops[count++] = new TreasureDrop(_maps[map.Tier].ItemId, 1);
        }

        return count;
    }

    /// <summary>Parses, validates and compiles a <c>treasure.json</c> document against <paramref name="items"/>.</summary>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or inconsistent.</exception>
    public static TreasureTable LoadFromJson(string json, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(items);
        TreasureDocument d = RuleDocumentReader.Read(json, EconomyJsonContext.Default.TreasureDocument, FileName, $"{FileName}: version must be >= 1.");

        Require(d.Version >= 1, "version must be >= 1");
        Require(d.CircleRadiusTiles is >= 8 and <= 64, "circleRadiusTiles must be 8..64");
        Require(d.DigSeconds is >= 1f and <= 30f, "digSeconds must be 1..30");
        Require(d.FindRadiusTiles is >= 0.5f and <= 4f, "findRadiusTiles must be 0.5..4");
        Require(d.VeryNearTiles > d.FindRadiusTiles && d.NearTiles > d.VeryNearTiles, "find < veryNear < near");
        Require(d.MinDistanceTiles >= 1 && d.MaxDistanceTiles > d.MinDistanceTiles && d.MaxDistanceTiles <= 4000, "bad distances");
        Require(d.GuardLeashTiles >= 8f && d.GuardAwaySeconds >= 1f, "bad guard leash");
        Require(d.MinGuards >= 1 && d.MaxGuards >= d.MinGuards && d.MaxGuards <= 8, "guards must be 1..8");
        Require(IsChance(d.EliteMapChance) && IsChance(d.BossMapChance) && IsChance(d.CryptChestMapChance) && IsChance(d.OutpostChestMapChance) && IsChance(d.FishingMapChance), "chances must be 0..1");
        Require(d.CryptRefillHours is >= 0.1f and <= 168f, "cryptRefillHours must be 0.1..168");
        Require(d.Motherlode is { ShareVeins: >= 1 and <= 8, RegrowHours: >= 0.1f and <= 168f }, "motherlode needs shareVeins 1..8 and regrowHours 0.1..168");
        Require(d.SeaPlaces is { MinGuards: >= 1, MaxGuards: <= 5 } sea && sea.MaxGuards >= sea.MinGuards, "seaPlaces guards must be 1..5");
        Require(d.SeaPlaces.Guards is { Count: > 0 }, "seaPlaces needs guards");
        Require(d.SeaPlaces.HealthShare is >= 0.2f and <= 2f && d.SeaPlaces.DamageShare is >= 0.2f and <= 2f, "seaPlaces shares must be 0.2..2");
        Require(d.SeaPlaces.AggroTiles is >= 2 and <= 12, "seaPlaces aggroTiles must be 2..12");
        Require(d.SeaPlaces.LeashTiles is >= 4 and <= 24 && d.SeaPlaces.RaiseTiles is >= 16 and <= 64 &&
            d.SeaPlaces.LeaveTiles > d.SeaPlaces.RaiseTiles, "seaPlaces needs leash 4..24, raise 16..64 and leave beyond raise");
        Require(d.SeaPlaces.RefillHours is >= 0.1f and <= 168f && IsChance(d.SeaPlaces.MapChance), "seaPlaces needs refillHours 0.1..168 and a chance");

        IReadOnlyList<TreasureMapEntry> entries = d.Maps ?? [];
        Require(entries.Count is >= 1 and <= 8, "maps must hold 1..8 entries");
        TreasureMap[] maps = new TreasureMap[entries.Count];
        for (int i = 0; i < entries.Count; i++)
        {
            TreasureMapEntry e = entries[i];
            ItemCatalogEntry item = Resolve(items, e.Item);
            Require(i == 0 || e.MinLevel > entries[i - 1].MinLevel, "maps must rise by minLevel");
            Require(e.MinGold >= 0 && e.MaxGold >= e.MinGold && e.MaxGold <= 1_000_000, $"'{e.Item}' has bad gold");
            Require(e.MaterialRolls is >= 0 and <= MaxDrops - 2, $"'{e.Item}' has bad materialRolls");
            Require(IsChance(e.ScrollChance) && IsChance(e.NextMapChance), $"'{e.Item}' has a bad chance");

            ImmutableArray<TreasureMaterial>.Builder materials = ImmutableArray.CreateBuilder<TreasureMaterial>();
            foreach (TreasureLootEntry m in e.Materials ?? [])
            {
                ItemCatalogEntry material = Resolve(items, m.Item);
                Require(m.Weight is > 0 and <= 100_000 && m.Min >= 1 && m.Max >= m.Min && m.Max <= material.MaxStack, $"material '{m.Item}' is invalid");
                materials.Add(new TreasureMaterial(material.Id, m.Weight, m.Min, m.Max));
            }

            Require(e.MaterialRolls == 0 || materials.Count > 0, $"'{e.Item}' rolls materials it does not list");
            maps[i] = new TreasureMap(
                (byte)(i + 1),
                item.Id,
                e.MinLevel,
                e.MinGold,
                e.MaxGold,
                e.MaterialRolls,
                materials.ToImmutable(),
                e.ScrollChance,
                e.ScrollChance > 0f ? Resolve(items, e.Scroll).Id : 0U,
                e.NextMapChance);
        }

        return new TreasureTable(d, maps, MineLootCompiler.Compile(d.MineBands, items), GreatRockTable.Compile(d.GreatRocks, items));
    }

    private static bool IsChance(float value) => value is >= 0f and <= 1f;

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
