// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using Carbon.Contracts.Items.Inventory;
using Carbon.Data.Registry;
using Carbon.Items.Serialization;
using Carbon.Primitives.Validation;

namespace Carbon.Items.Definitions;

/// <summary>
/// Validated, immutable item catalog loaded from <c>items.json</c>, indexed by numeric id and by code.
/// </summary>
public sealed class ItemCatalog : IStackSizeProvider
{
    private readonly DefinitionRegistry<uint, ItemCatalogEntry> _byId;
    private readonly FrozenDictionary<string, ItemCatalogEntry> _byCode;

    private ItemCatalog(DefinitionRegistry<uint, ItemCatalogEntry> byId, FrozenDictionary<string, ItemCatalogEntry> byCode)
    {
        _byId = byId;
        _byCode = byCode;
    }

    /// <summary>Gets every item definition in file order.</summary>
    public ReadOnlySpan<ItemCatalogEntry> All => _byId.All;

    /// <summary>Gets the number of items.</summary>
    public int Count => _byId.Count;

    /// <summary>
    /// Parses and validates an <c>items.json</c> document.
    /// </summary>
    /// <param name="json">JSON document text.</param>
    /// <returns>The validated catalog.</returns>
    /// <exception cref="InvalidDataException">Thrown when the document is malformed or inconsistent.</exception>
    public static ItemCatalog LoadFromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        ItemCatalogDocument document = RuleDocumentReader.Read(json, ItemsJsonContext.Default.ItemCatalogDocument, "items.json");

        return Create(document.Items ?? throw new InvalidDataException("items.json is empty."));
    }

    /// <summary>
    /// Largest item id the wire can carry: packets hold item ids as <see cref="ushort"/> (for example
    /// <c>InventorySlotChangedEvent.ItemId</c>, equipment looks and ground-loot archetypes), while the engine keeps
    /// <see cref="uint"/>. Rejecting larger ids at load keeps every engine-to-wire conversion lossless (audit DOM-7).
    /// </summary>
    public const uint MaxWireItemId = ushort.MaxValue;

    /// <summary>Lowest valid <c>requiredLevel</c>.</summary>
    public const int MinRequiredLevel = 1;

    /// <summary>Highest valid <c>requiredLevel</c> (the player level cap).</summary>
    public const int MaxRequiredLevel = 99;

    /// <summary>
    /// Builds a validated catalog from definitions.
    /// </summary>
    /// <param name="items">Item definitions.</param>
    /// <returns>The validated catalog.</returns>
    /// <exception cref="InvalidDataException">Thrown when ids/codes are duplicated or fields are out of range.</exception>
    public static ItemCatalog Create(IReadOnlyList<ItemCatalogEntry> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        Dictionary<string, ItemCatalogEntry> byCode = new(StringComparer.Ordinal);
        HashSet<uint> ids = [];
        for (int i = 0; i < items.Count; i++)
        {
            ItemCatalogEntry item = items[i];
            if (item.Id == 0 || string.IsNullOrWhiteSpace(item.Code))
            {
                throw new InvalidDataException($"Item #{i} must have a non-zero id and a code.");
            }

            if (item.Id > MaxWireItemId)
            {
                throw new InvalidDataException($"Item '{item.Code}' has id {item.Id}; item ids must be at most {MaxWireItemId} because the wire carries them as 16-bit values.");
            }

            if (!ids.Add(item.Id))
            {
                throw new InvalidDataException($"Duplicate item id {item.Id} ('{item.Code}').");
            }

            if (!byCode.TryAdd(item.Code, item))
            {
                throw new InvalidDataException($"Duplicate item code '{item.Code}'.");
            }

            if (item.MaxStack <= 0 || item.BasePrice < 0 || item.MaxDurability < 0f || item.Tier < 0)
            {
                throw new InvalidDataException($"Item '{item.Code}' has an out-of-range maxStack/basePrice/maxDurability/tier.");
            }

            if (item.CritChance is < 0f or > 1f || item.AttackRange < 0f || item.ProjectileSpeed < 0f || item.AttackManaCost < 0f)
            {
                throw new InvalidDataException($"Item '{item.Code}' has an out-of-range critChance/attackRange/projectileSpeed/attackManaCost.");
            }

            if (item.BoatSpeed is not 0f and not (>= 1f and <= 3f))
            {
                throw new InvalidDataException($"Item '{item.Code}' has boatSpeed {item.BoatSpeed}; it must be 0 or 1..3.");
            }

            if (item.MountSpeed is not 0f and not (>= 1f and <= 3f))
            {
                throw new InvalidDataException($"Item '{item.Code}' has mountSpeed {item.MountSpeed}; it must be 0 or 1..3.");
            }

            if (item.AttackSpeedBonus is < 0f or > 1f || !Enum.IsDefined(item.Material))
            {
                throw new InvalidDataException($"Item '{item.Code}' has an out-of-range attackSpeedBonus (0..1) or an unknown material.");
            }

            if (item.BagPlaces is < 0 or > 8 || (item.BagPlaces > 0 && item.Category != ItemCategory.Consumable))
            {
                throw new InvalidDataException($"Item '{item.Code}' has bagPlaces {item.BagPlaces}; a bag is a consumable that needs 1..8.");
            }

            if (item.RequiredLevel is < MinRequiredLevel or > MaxRequiredLevel)
            {
                throw new InvalidDataException($"Item '{item.Code}' has requiredLevel {item.RequiredLevel}; it must be {MinRequiredLevel}..{MaxRequiredLevel}.");
            }

            if (item.MaxDurability > 0f && item.MaxStack != 1)
            {
                throw new InvalidDataException($"Item '{item.Code}' wears out (maxDurability > 0) and must have maxStack 1.");
            }

            if (item.GrantsStatusDurationSeconds < 0f || !float.IsFinite(item.GrantsStatusDurationSeconds))
            {
                throw new InvalidDataException($"Item '{item.Code}' has an invalid grantsStatusDurationSeconds.");
            }

            if (!string.IsNullOrEmpty(item.GrantsStatusEffect) && item.GrantsStatusLevel < 1)
            {
                throw new InvalidDataException($"Item '{item.Code}' has grantsStatusLevel {item.GrantsStatusLevel}; it must be >= 1.");
            }

            if (item.GrantsStatusEffect is not null && string.IsNullOrWhiteSpace(item.GrantsStatusEffect))
            {
                throw new InvalidDataException($"Item '{item.Code}' has a whitespace-only grantsStatusEffect.");
            }

            if (item.CleansesStatusEffects is { Count: > 0 } cleanses)
            {
                for (int c = 0; c < cleanses.Count; c++)
                {
                    if (string.IsNullOrWhiteSpace(cleanses[c]))
                    {
                        throw new InvalidDataException($"Item '{item.Code}' has an empty or whitespace cleansesStatusEffects entry at index {c}.");
                    }
                }
            }

            if (item.BlindnessWard is < 0f or > 1f || !float.IsFinite(item.BlindnessWard))
            {
                throw new InvalidDataException($"Item '{item.Code}' has blindnessWard {item.BlindnessWard}; it must be in [0, 1].");
            }

            if (item.LightRadius < 0f || !float.IsFinite(item.LightRadius))
            {
                throw new InvalidDataException($"Item '{item.Code}' has an invalid lightRadius.");
            }

            if (item.LightRadius > 0f)
            {
                if (!TryParseHexRgb(item.LightColorHex, out _, out _, out _))
                {
                    throw new InvalidDataException($"Item '{item.Code}' emits light (lightRadius > 0) and must specify a valid #RRGGBB lightColorHex.");
                }

                if (item.LightIntensity is <= 0f or > 2f || !float.IsFinite(item.LightIntensity))
                {
                    throw new InvalidDataException($"Item '{item.Code}' emits light and must have lightIntensity in (0, 2].");
                }
            }

            if (item.Charge is { } charge && !IsValidCharge(charge))
            {
                throw new InvalidDataException(
                    $"Item '{item.Code}' has a charge out of range: burnSeconds (0..30], setDownTiles (0..10], reachTiles (0..4], " +
                    "rockDamage and monsterDamage above 0, rockTier 1..5 and selfHarmShare 0..1.");
            }
        }

        return new ItemCatalog(new DefinitionRegistry<uint, ItemCatalogEntry>(items), byCode.ToFrozenDictionary(StringComparer.Ordinal));
    }

    /// <summary>
    /// Looks up an item by numeric id.
    /// </summary>
    /// <param name="id">Item id.</param>
    /// <param name="item">The item when found.</param>
    /// <returns><see langword="true"/> when found.</returns>
    public bool TryGet(uint id, [MaybeNullWhen(false)] out ItemCatalogEntry item) => _byId.TryGet(id, out item);

    /// <summary>
    /// Looks up an item by code.
    /// </summary>
    /// <param name="code">Item code.</param>
    /// <param name="item">The item when found.</param>
    /// <returns><see langword="true"/> when found.</returns>
    public bool TryGetByCode(string code, [MaybeNullWhen(false)] out ItemCatalogEntry item)
    {
        ArgumentNullException.ThrowIfNull(code);
        return _byCode.TryGetValue(code, out item);
    }

    /// <summary>
    /// Resolves an item code to its numeric id.
    /// </summary>
    /// <param name="code">Item code.</param>
    /// <returns>The numeric id.</returns>
    /// <exception cref="InvalidDataException">Thrown when the code is unknown.</exception>
    public uint ResolveId(string code) =>
        this.TryGetByCode(code, out ItemCatalogEntry? item)
            ? item.Id
            : throw new InvalidDataException($"Unknown item code '{code}'.");

    /// <summary>
    /// Builds the runtime <see cref="ItemArchetype"/> registry (combat, tool, armor and consumable stats) from this catalog.
    /// </summary>
    /// <returns>A registry with one archetype per item, in file order.</returns>
    public DefinitionRegistry<uint, ItemArchetype> BuildArchetypeRegistry()
    {
        ReadOnlySpan<ItemCatalogEntry> all = _byId.All;
        ItemArchetype[] archetypes = new ItemArchetype[all.Length];
        for (int i = 0; i < all.Length; i++)
        {
            archetypes[i] = ToArchetype(all[i]);
        }

        return new DefinitionRegistry<uint, ItemArchetype>(archetypes);
    }

    /// <summary>
    /// Converts one catalog entry into its runtime archetype.
    /// </summary>
    /// <param name="item">Catalog entry.</param>
    /// <returns>The archetype.</returns>
    public static ItemArchetype ToArchetype(ItemCatalogEntry item)
    {
        ArgumentNullException.ThrowIfNull(item);
        ItemLightSpec light = item.LightRadius > 0f && TryParseHexRgb(item.LightColorHex, out byte r, out byte g, out byte b)
            ? new ItemLightSpec(item.LightRadius, r, g, b, item.LightIntensity, item.LightFlicker)
            : ItemLightSpec.None;

        string[] cleansedEffects = CopyStrings(item.CleansesStatusEffects);

        return new ItemArchetype(
            item.Id,
            item.Code,
            item.Category,
            item.MaxStack,
            item.EquipSlot,
            item.HarvestTier,
            item.MaxDurability,
            item.PlaceableStructureType,
            item.Name,
            item.BaseDamage,
            item.CritChance,
            item.FloraHarvestDamage,
            item.MineralHarvestDamage,
            item.ArmorDefense,
            item.BonusHealth,
            item.BonusMana,
            item.HealHealth,
            item.RestoreMana,
            item.RestoreStamina,
            item.ActionHint,
            item.AttackRange,
            item.ProjectileSpeed,
            item.ProjectileArchetype,
            item.AttackManaCost,
            item.Capabilities,
            item.Material,
            item.AttackSpeedBonus,
            item.UnlocksSkillId,
            (ushort)item.RequiredLevel)
        {
            GrantsStatusEffect = item.GrantsStatusEffect,
            GrantsStatusDurationSeconds = item.GrantsStatusDurationSeconds,
            GrantsStatusLevel = item.GrantsStatusLevel,
            CleansesStatusEffects = cleansedEffects,
            BlindnessWard = item.BlindnessWard,
            TriggersHomeRecall = item.TriggersHomeRecall,
            StartsDefence = item.StartsDefence,
            CallsWorldBoss = item.CallsWorldBoss,
            ResetsAttributes = item.ResetsAttributes,
            BagPlaces = (byte)item.BagPlaces,
            Light = light,
            BoatSpeed = item.BoatSpeed,
            MountSpeed = item.MountSpeed,
            Firework = item.Firework,
            Charge = item.Charge,
        };
    }

    // Written so that NaN fails every test.
    private static bool IsValidCharge(ItemChargeConfig charge) =>
        charge.BurnSeconds is > 0f and <= 30f &&
        charge.SetDownTiles is > 0f and <= 10f &&
        charge.ReachTiles is > 0f and <= 4f &&
        charge.RockDamage is > 0f and <= 100_000f &&
        charge.RockTier is >= 1 and <= 5 &&
        charge.MonsterDamage is > 0f and <= 100_000f &&
        charge.SelfHarmShare is >= 0f and <= 1f;

    private static string[] CopyStrings(IReadOnlyList<string>? source)
    {
        if (source is null || source.Count == 0)
        {
            return [];
        }

        string[] copy = new string[source.Count];
        for (int i = 0; i < source.Count; i++)
        {
            copy[i] = source[i];
        }

        return copy;
    }

    private static bool TryParseHexRgb(string? hex, out byte r, out byte g, out byte b)
    {
        if (hex is { Length: 7 } && hex[0] == '#' &&
            TryParseHexByte(hex[1], hex[2], out r) &&
            TryParseHexByte(hex[3], hex[4], out g) &&
            TryParseHexByte(hex[5], hex[6], out b))
        {
            return true;
        }

        r = 0;
        g = 0;
        b = 0;
        return false;
    }

    private static bool TryParseHexByte(char hi, char lo, out byte value)
    {
        int h = HexDigit(hi);
        int l = HexDigit(lo);
        if (h < 0 || l < 0)
        {
            value = 0;
            return false;
        }

        value = (byte)((h << 4) | l);
        return true;
    }

    private static int HexDigit(char c) => c switch
    {
        >= '0' and <= '9' => c - '0',
        >= 'a' and <= 'f' => 10 + (c - 'a'),
        >= 'A' and <= 'F' => 10 + (c - 'A'),
        _ => -1,
    };

    /// <inheritdoc/>
    public int GetMaxStack(uint itemId) => _byId.TryGet(itemId, out ItemCatalogEntry? item) ? item.MaxStack : 1;
}
