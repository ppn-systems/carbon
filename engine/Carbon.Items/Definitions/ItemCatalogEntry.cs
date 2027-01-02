// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Text.Json.Serialization;
using Carbon.Contracts.Items.Inventory;
using Carbon.Data.Abstractions;

namespace Carbon.Items.Definitions;

/// <summary>
/// Data-driven item definition loaded from <c>resources/config/items.json</c>.
/// Carries the economy-facing fields (rarity, tier, base price, theme tags) shared by loot, crafting and vendors.
/// Nutrition is owned by <c>food.json</c> (survival), not by this catalog.
/// </summary>
public sealed record ItemCatalogEntry : IDataDefinition<uint>
{
    /// <summary>Gets the stable numeric item identifier (matches <see cref="ItemArchetype.Id"/> where both exist).</summary>
    public uint Id { get; set; }

    /// <summary>Gets the stable symbolic code (e.g. <c>slime_gel</c>) referenced by loot tables and recipes.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Gets the human-readable display name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets the broad item category.</summary>
    public ItemCategory Category { get; set; }

    /// <summary>Gets the rarity tier.</summary>
    public ItemRarity Rarity { get; set; }

    /// <summary>Gets the progression tier (<c>0</c> = raw/basic … <c>5</c> = endgame).</summary>
    public int Tier { get; set; }

    /// <summary>Gets the maximum quantity per inventory slot.</summary>
    public int MaxStack { get; set; } = 99;

    /// <summary>Gets the reference value in gold used for vendor buy/sell, repair and fee calculations.</summary>
    public long BasePrice { get; set; }

    /// <summary>Gets the maximum durability (<c>0</c> for items that never wear out).</summary>
    public float MaxDurability { get; set; }

    /// <summary>Gets a value indicating whether NPC vendors sell this item to players.</summary>
    public bool VendorBuyable { get; set; }

    /// <summary>Gets the equipment slot the item goes into (<see cref="EquipmentSlotKind.None"/> when not equippable).</summary>
    public EquipmentSlotKind EquipSlot { get; set; }

    /// <summary>Gets the harvest power tier of tools.</summary>
    public byte HarvestTier { get; set; }

    /// <summary>Gets the <c>StructureKind</c> byte placed by placeable kits.</summary>
    public byte PlaceableStructureType { get; set; }

    /// <summary>Gets or sets the season value of the firework this item sets off (ADR-109 D5); 0 is none.</summary>
    public byte Firework { get; set; }

    /// <summary>Gets or sets what the charge this item is does (ADR-228 D5); <see langword="null"/> = not a charge.</summary>
    public ItemChargeConfig? Charge { get; set; }

    /// <summary>Gets the baseline melee combat damage.</summary>
    public float BaseDamage { get; set; } = 12f;

    /// <summary>Gets the critical strike probability (<c>0..1</c>).</summary>
    public float CritChance { get; set; }

    /// <summary>Gets the harvest power against trees and flora.</summary>
    public float FloraHarvestDamage { get; set; } = 20f;

    /// <summary>Gets the harvest power against stone, ore and crystal.</summary>
    public float MineralHarvestDamage { get; set; } = 10f;

    /// <summary>Gets the flat defense when equipped.</summary>
    public float ArmorDefense { get; set; }

    /// <summary>Gets the bonus maximum health when equipped.</summary>
    public float BonusHealth { get; set; }

    /// <summary>Gets the bonus maximum mana when equipped.</summary>
    public float BonusMana { get; set; }

    /// <summary>Gets the health restored when consumed.</summary>
    public float HealHealth { get; set; }

    /// <summary>Gets the mana restored when consumed.</summary>
    public float RestoreMana { get; set; }

    /// <summary>Gets the stamina restored when consumed.</summary>
    public float RestoreStamina { get; set; }

    /// <summary>Gets the concise HUD tooltip hint.</summary>
    public string ActionHint { get; set; } = string.Empty;

    /// <summary>Gets the melee or projectile range in world units.</summary>
    public float AttackRange { get; set; } = 72f;

    /// <summary>Gets the speed, as a multiple of walking, of the boat this item is (ADR-094); <c>0</c> = not a boat.</summary>
    public float BoatSpeed { get; set; }

    /// <summary>Gets the speed, as a multiple of walking, of the mount this item is (ADR-105); <c>0</c> = not a mount.</summary>
    public float MountSpeed { get; set; }

    /// <summary>Gets the projectile speed (<c>0</c> = melee).</summary>
    public float ProjectileSpeed { get; set; }

    /// <summary>Gets the projectile visual archetype byte.</summary>
    public byte ProjectileArchetype { get; set; }

    /// <summary>Gets the mana cost per shot or cast.</summary>
    public float AttackManaCost { get; set; }

    /// <summary>Gets the explicit tool/weapon capability flags.</summary>
    public ToolCapabilities Capabilities { get; set; }

    /// <summary>Gets what the tool or weapon is made of (<see cref="ItemMaterial.None"/> when not stated).</summary>
    public ItemMaterial Material { get; set; }

    /// <summary>
    /// Gets the attack speed a held weapon adds (<c>0..1</c>; <c>0.25</c> = 25 % faster swings), capped with every other
    /// attack speed source by <c>progression.json</c> <c>caps.attackSpeed</c>.
    /// </summary>
    public float AttackSpeedBonus { get; set; }

    /// <summary>Gets the optional active skill ID unlocked once when consuming a Skill Scroll (<c>0</c> = none).</summary>
    public ushort UnlocksSkillId { get; set; }

    /// <summary>Gets the minimum player level (<c>1..99</c>) needed to equip the item and receive its stats.</summary>
    public int RequiredLevel { get; set; } = 1;

    /// <summary>Gets the optional status effect key granted when consuming this item.</summary>
    public string? GrantsStatusEffect { get; init; }

    /// <summary>Gets the optional override duration in seconds for <see cref="GrantsStatusEffect"/> (<c>0</c> = catalog default).</summary>
    public float GrantsStatusDurationSeconds { get; init; }

    /// <summary>Gets the status effect level granted when consuming this item.</summary>
    [JsonInclude]
    public int GrantsStatusLevel { get; internal set; } = 1;

    /// <summary>Gets the status effect keys cleansed when consuming this item.</summary>
    [JsonInclude]
    public IReadOnlyList<string> CleansesStatusEffects { get; internal set; } = [];

    /// <summary>Gets the fractional Blindness attenuation granted while held or equipped (<c>0..1</c>).</summary>
    public float BlindnessWard { get; init; }

    /// <summary>Gets a value indicating whether consuming this item triggers a recall to the player's bound Home Bed or Waystone.</summary>
    public bool TriggersHomeRecall { get; init; }

    /// <summary>Gets whether using the item starts a base defence battle beside a guard post (ADR-096).</summary>
    public bool StartsDefence { get; init; }

    /// <summary>Gets whether using the item calls a world boss in a singleplayer world (ADR-201).</summary>
    public bool CallsWorldBoss { get; init; }

    /// <summary>Gets whether only a singleplayer world has the item: a public server neither loads nor serves it (ADR-201).</summary>
    public bool SingleplayerOnly { get; init; }

    /// <summary>Gets a value indicating whether consuming this item resets all allocated primary attributes and refunds 100% of spent Potential (ADR-081).</summary>
    public bool ResetsAttributes { get; init; }

    /// <summary>Gets the free slots opening the item asks for; above 0 the item is a bag of <c>item_bags.json</c> (ADR-230).</summary>
    public int BagPlaces { get; init; }

    /// <summary>Gets the optional emitted light radius in world units (<c>0</c> = no light).</summary>
    public float LightRadius { get; init; }

    /// <summary>Gets the optional emitted light color in <c>#RRGGBB</c> hexadecimal format.</summary>
    public string? LightColorHex { get; init; }

    /// <summary>Gets the optional emitted light intensity (<c>&gt; 0..2</c> when <see cref="LightRadius"/> &gt; 0).</summary>
    public float LightIntensity { get; init; }

    /// <summary>Gets a value indicating whether the emitted light flickers.</summary>
    public bool LightFlicker { get; init; }

    /// <summary>Gets the theme tags (monster family such as <c>slime</c>, or <c>generic</c>) used by loot validation.</summary>
    public IReadOnlyList<string> Tags { get; set; } = [];
}
