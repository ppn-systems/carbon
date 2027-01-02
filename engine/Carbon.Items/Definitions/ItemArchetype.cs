// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Items.Inventory;
using Carbon.Data.Abstractions;

namespace Carbon.Items.Definitions;

/// <summary>
/// Immutable static definition describing an item type's stacking, equipment slot, harvest tier, and placement behavior.
/// </summary>
/// <param name="Id">Unique numeric item definition identifier.</param>
/// <param name="Code">Stable symbolic string key (e.g. <c>iron_pickaxe</c>).</param>
/// <param name="Category">High-level item category.</param>
/// <param name="MaxStackSize">Maximum stack quantity per inventory slot.</param>
/// <param name="EquipSlot">Target equipment slot, or <see cref="EquipmentSlotKind.None"/> if not equippable.</param>
/// <param name="HarvestTier">Harvesting power tier for tools interacting with world props/structures.</param>
/// <param name="MaxDurability">Maximum durability (0 for indestructible/non-durable items).</param>
/// <param name="PlaceableStructureType">Optional <c>Carbon.Maps.Building.StructureKind</c> byte when <see cref="Category"/> is <see cref="ItemCategory.Placeable"/>.</param>
/// <param name="DisplayName">Human-readable display name.</param>
/// <param name="BaseDamage">Baseline melee combat damage.</param>
/// <param name="CritChance">Critical strike probability (<c>0..1</c>).</param>
/// <param name="FloraHarvestDamage">Baseline harvest power against trees/flora.</param>
/// <param name="MineralHarvestDamage">Baseline harvest power against stone/ore/crystal.</param>
/// <param name="ArmorDefense">Flat defense contributed when equipped.</param>
/// <param name="BonusHealth">Bonus maximum health contributed when equipped.</param>
/// <param name="BonusMana">Bonus maximum mana contributed when equipped.</param>
/// <param name="HealHealth">Health restored on consumable use.</param>
/// <param name="RestoreMana">Mana restored on consumable use.</param>
/// <param name="RestoreStamina">Stamina restored on consumable use.</param>
/// <param name="ActionHint">Concise HUD tooltip hint.</param>
/// <param name="AttackRange">Effective melee strike or ballistic projectile range in world units.</param>
/// <param name="ProjectileSpeed">World units per second when firing projectiles (<c>0</c> = melee strike).</param>
/// <param name="ProjectileArchetype">Visual projectile archetype byte (<c>1</c>=Arrow, <c>2</c>=ArcaneBolt, <c>3</c>=CrystalArrow).</param>
/// <param name="Material">What the tool or weapon is made of.</param>
/// <param name="AttackSpeedBonus">Attack speed added while the weapon is held (<c>0..1</c>).</param>
/// <param name="AttackManaCost">Mana consumed per primary projectile shot/cast (<c>0</c> for physical weapons).</param>
/// <param name="Capabilities">Explicit capability bitmask replacing heuristic damage-threshold checks.</param>
/// <param name="UnlocksSkillId">Optional active skill ID unlocked once when consuming a Skill Scroll (<c>0</c> = none).</param>
/// <param name="RequiredLevel">Minimum player level (<c>1..99</c>) to equip the item and receive its stats.</param>
public sealed record ItemArchetype(
    uint Id,
    string Code,
    ItemCategory Category,
    int MaxStackSize = 99,
    EquipmentSlotKind EquipSlot = EquipmentSlotKind.None,
    byte HarvestTier = 0,
    float MaxDurability = 0f,
    byte PlaceableStructureType = 0,
    string DisplayName = "",
    float BaseDamage = 12f,
    float CritChance = 0f,
    float FloraHarvestDamage = 20f,
    float MineralHarvestDamage = 10f,
    float ArmorDefense = 0f,
    float BonusHealth = 0f,
    float BonusMana = 0f,
    float HealHealth = 0f,
    float RestoreMana = 0f,
    float RestoreStamina = 0f,
    string ActionHint = "",
    float AttackRange = 72f,
    float ProjectileSpeed = 0f,
    byte ProjectileArchetype = 0,
    float AttackManaCost = 0f,
    ToolCapabilities Capabilities = ToolCapabilities.None,
    ItemMaterial Material = ItemMaterial.None,
    float AttackSpeedBonus = 0f,
    ushort UnlocksSkillId = 0,
    ushort RequiredLevel = 1) : IDataDefinition<uint>
{
    /// <summary>Gets the speed, as a multiple of walking, of the boat this item is (ADR-094); <c>0</c> = not a boat.</summary>
    public float BoatSpeed { get; init; }

    /// <summary>Gets the speed, as a multiple of walking, of the mount this item is (ADR-105); <c>0</c> = not a mount.</summary>
    public float MountSpeed { get; init; }

    /// <summary>Gets the season value of the firework this item sets off (ADR-109 D5); <c>0</c> = not a firework.</summary>
    public byte Firework { get; init; }

    /// <summary>Gets what the charge this item is does (ADR-228 D5); <see langword="null"/> = not a charge.</summary>
    public ItemChargeConfig? Charge { get; init; }

    /// <summary>Gets the optional status effect key granted when consuming this item.</summary>
    public string? GrantsStatusEffect { get; init; }

    /// <summary>Gets the optional override duration in seconds for <see cref="GrantsStatusEffect"/> (<c>0</c> = catalog default).</summary>
    public float GrantsStatusDurationSeconds { get; init; }

    /// <summary>Gets the status effect level granted when consuming this item.</summary>
    public int GrantsStatusLevel { get; init; } = 1;

    /// <summary>Gets the status effect keys cleansed when consuming this item.</summary>
    public IReadOnlyList<string> CleansesStatusEffects { get; init; } = [];

    /// <summary>Gets the fractional Blindness attenuation granted while held or equipped (<c>0..1</c>).</summary>
    public float BlindnessWard { get; init; }

    /// <summary>Gets a value indicating whether consuming this item triggers a recall to the player's bound Home Bed or Waystone.</summary>
    public bool TriggersHomeRecall { get; init; }

    /// <summary>Gets whether using the item starts a base defence battle beside a guard post (ADR-096).</summary>
    public bool StartsDefence { get; init; }

    /// <summary>Gets whether using the item calls a world boss in a singleplayer world (ADR-201).</summary>
    public bool CallsWorldBoss { get; init; }

    /// <summary>Gets a value indicating whether consuming this item resets all allocated primary attributes and refunds 100% of spent Potential (ADR-081).</summary>
    public bool ResetsAttributes { get; init; }

    /// <summary>Gets the free slots opening this bag asks for (ADR-230); <c>0</c> = not a bag.</summary>
    public byte BagPlaces { get; init; }

    /// <summary>Gets the point light emission specification when held or equipped.</summary>
    public ItemLightSpec Light { get; init; }
}
