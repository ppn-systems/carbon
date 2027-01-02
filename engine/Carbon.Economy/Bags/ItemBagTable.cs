// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using Carbon.Economy.Serialization;
using Carbon.Items.Definitions;
using Carbon.Primitives.Validation;

namespace Carbon.Economy.Bags;

/// <summary>
/// The validated, immutable, server-only bags compiled from <c>resources/config/item_bags.json</c> (ADR-230 D2): what every
/// item of <c>items.json</c> that is a bag holds.
/// </summary>
public sealed class ItemBagTable
{
    /// <summary>Server-only config file name.</summary>
    public const string FileName = "item_bags.json";

    private readonly FrozenDictionary<uint, ItemBag> _bags;

    private ItemBagTable(Dictionary<uint, ItemBag> bags) => _bags = bags.ToFrozenDictionary();

    /// <summary>Gets every bag.</summary>
    public IReadOnlyCollection<ItemBag> All => _bags.Values;

    /// <summary>Gets the bag an item is.</summary>
    public bool TryGet(uint itemId, [MaybeNullWhen(false)] out ItemBag bag) => _bags.TryGetValue(itemId, out bag);

    /// <summary>
    /// Parses, validates and compiles the document against <paramref name="items"/>; <see langword="null"/> stands for no
    /// document, which is refused when <paramref name="items"/> has a bag.
    /// </summary>
    /// <exception cref="InvalidDataException">Thrown when the document is missing, malformed or inconsistent.</exception>
    public static ItemBagTable LoadFromJson(string? json, ItemCatalog items)
    {
        ArgumentNullException.ThrowIfNull(items);
        ItemBagDocument document = json is null
            ? new ItemBagDocument { Version = 1 }
            : RuleDocumentReader.Read(json, EconomyJsonContext.Default.ItemBagDocument, FileName);
        Require(document.Version == 1, "version must be 1");

        Dictionary<uint, ItemBag> bags = [];
        foreach (ItemBagEntry entry in document.Bags)
        {
            ItemBag bag = Compile(entry, items);
            Require(bags.TryAdd(bag.ItemId, bag), $"'{entry.Item}' is listed twice");
        }

        foreach (ItemCatalogEntry item in items.All)
        {
            Require(item.BagPlaces == 0 || bags.ContainsKey(item.Id), $"the bag '{item.Code}' has no contents");
        }

        return new ItemBagTable(bags);
    }

    private static ItemBag Compile(ItemBagEntry entry, ItemCatalog items)
    {
        string at = $"bag '{entry.Item}'";
        ItemCatalogEntry bag = Item(entry.Item, items);
        Require(bag.BagPlaces > 0, $"{at} is not a bag in items.json");
        Require(entry.Picks is >= 1 and <= 8, $"{at} draws 1 to 8 things");
        Require(entry.Contents.Count > 0, $"{at} is empty");

        ItemBagLine[] lines = new ItemBagLine[entry.Contents.Count];
        int stacks = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            ItemBagLineEntry line = entry.Contents[i];
            Require(line.Weight > 0 && line.Min is > 0 && line.Max >= line.Min && line.Max <= 99, $"{at} line {i} needs a positive weight and a stack of 1 to 99");
            Require((line.Gem > 0) != (line.Item.Length > 0), $"{at} line {i} names an item or a gem level");
            ItemCatalogEntry[] drawn = line.Gem > 0 ? Gems(entry.GemKinds, line.Gem, items) : [Item(line.Item, items)];
            uint[] ids = new uint[drawn.Length];
            for (int d = 0; d < drawn.Length; d++)
            {
                ids[d] = drawn[d].Id;
                stacks = Math.Max(stacks, ((line.Max - 1) / drawn[d].MaxStack) + 1);
            }

            lines[i] = new ItemBagLine(ids, line.Min, line.Max, line.Weight);
        }

        // The client knows only this number, and asks for that much room before it sends.
        Require(bag.BagPlaces == entry.Picks * stacks, $"{at} needs \"bagPlaces\": {entry.Picks * stacks} in items.json");
        return new ItemBag(bag.Id, entry.Picks, lines);
    }

    // A gem of a kind and level is the item kind_level (gems.json).
    private static ItemCatalogEntry[] Gems(IReadOnlyList<string> kinds, int level, ItemCatalog items)
    {
        Require(kinds.Count > 0, "a line with a gem level needs gem kinds");
        ItemCatalogEntry[] gems = new ItemCatalogEntry[kinds.Count];
        for (int i = 0; i < gems.Length; i++)
        {
            gems[i] = Item($"{kinds[i]}_{level}", items);
        }

        return gems;
    }

    private static ItemCatalogEntry Item(string code, ItemCatalog items) =>
        items.TryGetByCode(code, out ItemCatalogEntry? item)
            ? item
            : throw new InvalidDataException($"{FileName} names unknown item '{code}'.");

    private static void Require(bool condition, string rule)
    {
        if (!condition)
        {
            throw new InvalidDataException($"{FileName}: {rule}.");
        }
    }
}
