// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Serialization;
using Carbon.Items.Sockets.Config;
using Carbon.Primitives.Validation;

namespace Carbon.Items.Sockets;

/// <summary>
/// Reads and checks <c>gems.json</c> (ADR-093, ADR-198) and compiles the <see cref="GemCatalog"/>. A kind that is missing,
/// doubled or without an item refuses the load with a message that names it.
/// </summary>
internal static class GemCatalogCompiler
{
    private const int MostCut = 4;

    public static GemCatalog Compile(string json, ItemCatalog items)
    {
        GemDocument document = RuleDocumentReader.Read(json, ItemsJsonContext.Default.GemDocument, "gems.json", "gems.json: is empty.");

        if (document.InsertGoldPerTier < 0L || document.InsertGoldPerTier > 1_000_000L ||
            document.RemoveCostMultiplier is < 1 or > 100 || document.CombineCount is < 2 or > 99)
        {
            throw Fail("needs insertGoldPerTier >= 0, removeCostMultiplier >= 1 and combineCount >= 2.");
        }

        if (document.CutCount is < 1 or > MostCut)
        {
            throw Fail($"needs cutCount from 1 to {MostCut}.");
        }

        if (!Rising(document.CombineGold, Gem.Levels - 1))
        {
            throw Fail($"needs {Gem.Levels - 1} combineGold values from 0 to 1000000, one for each level made, each above the one before.");
        }

        if (!items.TryGetByCode(document.RoughGem, out ItemCatalogEntry? rough))
        {
            throw Fail($"names unknown rough gem '{document.RoughGem}'.");
        }

        return new GemCatalog(
            CompileSockets(document.SocketsByTier, items),
            CompileKinds(document.Gems, items),
            document.InsertGoldPerTier,
            document.RemoveCostMultiplier,
            new GemCraft(rough.Id, document.CutCount, document.CombineCount, [.. document.CombineGold]),
            CompileDrill(document.Drill, document.SocketsByTier.Count, items));
    }

    private static bool Rising(IReadOnlyList<long>? values, int count)
    {
        if (values?.Count != count || !Within(values, 0L, 1_000_000L))
        {
            return false;
        }

        for (int i = 1; i < count; i++)
        {
            if (values[i] <= values[i - 1])
            {
                return false;
            }
        }

        return true;
    }

    private static DrillRules CompileDrill(GemDrillDefinition? drill, int tiers, ItemCatalog items)
    {
        if (drill is null || !items.TryGetByCode(drill.Bit, out ItemCatalogEntry? bit))
        {
            throw Fail($"needs drill.bit to name an item, not '{drill?.Bit}'.");
        }

        if (drill.Chances?.Count != ItemSockets.Capacity || !Within(drill.Chances, float.Epsilon, 1f))
        {
            throw Fail($"needs {ItemSockets.Capacity} drill.chances in (0, 1], one for each socket.");
        }

        if (drill.GoldByTier?.Count != tiers || !Within(drill.GoldByTier, 0L, 1_000_000L))
        {
            throw Fail($"needs drill.goldByTier with {tiers} values from 0 to 1000000, one for each tier of socketsByTier.");
        }

        return new DrillRules(bit.Id, [.. drill.Chances], [.. drill.GoldByTier]);
    }

    // Also false for a chance that is not a number.
    private static bool Within<T>(IReadOnlyList<T> values, T least, T most)
        where T : System.Numerics.INumber<T>
    {
        foreach (T value in values)
        {
            if (!(value >= least && value <= most))
            {
                return false;
            }
        }

        return true;
    }

    private static Dictionary<uint, (byte Count, bool IsWeapon)> CompileSockets(IReadOnlyList<int> byTier, ItemCatalog items)
    {
        if (byTier is null || byTier.Count == 0)
        {
            throw Fail("has no socketsByTier.");
        }

        foreach (int count in byTier)
        {
            if (count is < 0 or > ItemSockets.Capacity)
            {
                throw Fail($"allows 0 to {ItemSockets.Capacity} sockets per tier.");
            }
        }

        Dictionary<uint, (byte Count, bool IsWeapon)> sockets = [];
        foreach (ItemCatalogEntry item in items.All)
        {
            if (item.Category is not (ItemCategory.Weapon or ItemCategory.Armor))
            {
                continue;
            }

            int count = byTier[Math.Clamp(item.Tier, 1, byTier.Count) - 1];
            if (count > 0)
            {
                sockets[item.Id] = ((byte)count, item.Category == ItemCategory.Weapon);
            }
        }

        return sockets;
    }

    private static GemTable CompileKinds(IReadOnlyList<GemEntryDefinition> entries, ItemCatalog items)
    {
        Dictionary<GemKind, GemEntryDefinition> byKind = [];
        foreach (GemEntryDefinition entry in entries ?? [])
        {
            if (entry is null || !Enum.IsDefined(entry.Kind))
            {
                throw Fail("has an entry of no known gem kind.");
            }

            if (!byKind.TryAdd(entry.Kind, entry))
            {
                throw Fail($"names gem '{entry.Kind}' twice.");
            }
        }

        (GemStat Stat, float Value)[] effects = new (GemStat, float)[Gem.MaxCode * 2];
        uint[] itemByCode = new uint[Gem.MaxCode];
        Dictionary<uint, byte> codeByItem = [];
        foreach (GemKind kind in Enum.GetValues<GemKind>())
        {
            if (!byKind.TryGetValue(kind, out GemEntryDefinition? entry))
            {
                throw Fail($"is missing gem '{kind}'.");
            }

            CompileItems(entry, items, itemByCode, codeByItem);
            CompileEffects(entry, effects);
        }

        return new GemTable([.. effects], [.. itemByCode], codeByItem);
    }

    private static void CompileItems(GemEntryDefinition entry, ItemCatalog items, uint[] itemByCode, Dictionary<uint, byte> codeByItem)
    {
        if (entry.Items?.Count != Gem.Levels)
        {
            throw Fail($"gem '{entry.Kind}' needs {Gem.Levels} items, one for each level.");
        }

        for (int level = 1; level <= Gem.Levels; level++)
        {
            string code = entry.Items[level - 1];
            if (!items.TryGetByCode(code, out ItemCatalogEntry? item))
            {
                throw Fail($"gem '{entry.Kind}' names unknown item '{code}'.");
            }

            Gem gem = Gem.Of(entry.Kind, level);
            if (!codeByItem.TryAdd(item.Id, gem.Code))
            {
                throw Fail($"gem '{entry.Kind}' uses item '{code}', which is another gem already.");
            }

            itemByCode[gem.Code - 1] = item.Id;
        }
    }

    private static void CompileEffects(GemEntryDefinition entry, (GemStat Stat, float Value)[] effects)
    {
        for (int side = 0; side < 2; side++)
        {
            GemEffectDefinition? effect = side == 0 ? entry.Weapon : entry.Armor;
            if (effect is null || effect.Stat == GemStat.None || !Enum.IsDefined(effect.Stat) || effect.Values?.Count != Gem.Levels)
            {
                throw Fail($"gem '{entry.Kind}' needs a stat and {Gem.Levels} values for weapon and armor.");
            }

            for (int level = 1; level <= Gem.Levels; level++)
            {
                float value = effect.Values[level - 1];
                if (!(value > 0f && value <= 100f))
                {
                    throw Fail($"gem '{entry.Kind}' has a value outside (0, 100].");
                }

                effects[((Gem.Of(entry.Kind, level).Code - 1) * 2) + side] = (effect.Stat, value);
            }
        }
    }

    private static InvalidDataException Fail(string message) => new($"gems.json: {message}");
}
