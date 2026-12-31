// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Presence;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Primitives.Random;

namespace Carbon.Progression.Actors;

/// <summary>
/// Deterministic strength-scaled equipment roller for humanoid monsters (swords and armor sets matching player gear).
/// </summary>
public static class MonsterEquipmentPolicy
{
    /// <summary>Wood sword item identifier (<c>items.json</c> id 189).</summary>
    public const ushort WoodSword = 189;

    /// <summary>Copper sword item identifier (<c>items.json</c> id 180).</summary>
    public const ushort CopperSword = 180;

    /// <summary>Ultra-low chance (0.15%) for a monster to drop one of its actually equipped pieces on death.</summary>
    public const float EquippedItemDropChance = 0.0015f;

    /// <summary>
    /// Rolls randomized sword and armor gear for <paramref name="archetypeId"/> scaled by <paramref name="level"/>,
    /// <paramref name="rank"/>, and <paramref name="isNight"/>.
    /// </summary>
    public static MonsterEquipmentLoadout Roll(
        ushort archetypeId,
        int level,
        MonsterRank rank,
        bool isNight,
        ItemCatalog? items,
        ref DeterministicRandom rng)
    {
        if (!SupportsRandomGear(archetypeId))
        {
            return MonsterEquipmentLoadout.None;
        }

        int rankBonus = rank switch
        {
            MonsterRank.Veteran => 4,
            MonsterRank.Elite => 8,
            MonsterRank.Champion => 14,
            MonsterRank.Mythic => 22,
            MonsterRank.Boss => 25,
            MonsterRank.Normal or _ => 0,
        };
        int strength = Math.Max(1, level) + rankBonus + (isNight ? 3 : 0);

        ushort weaponId = archetypeId == WorldActorCatalog.DeathKnight
            ? RollSword(strength, ref rng)
            : (ushort)0;

        byte weaponUpgrade = weaponId != 0 && strength >= 18 && rng.NextFloat() < Math.Clamp((strength - 14) * 0.03f, 0.10f, 0.65f)
            ? (byte)Math.Clamp(1 + (strength >= 28 ? 1 : 0) + (rank >= MonsterRank.Champion ? 1 : 0), 1, 3)
            : (byte)0;

        // Armor piece equip probability scales smoothly with monster strength.
        float armorChance = archetypeId == WorldActorCatalog.DeathKnight
            ? Math.Clamp(0.28f + (strength * 0.025f), 0.30f, 0.95f)
            : Math.Clamp(0.12f + (strength * 0.018f), 0.15f, 0.70f);

        ushort headId = RollArmorPiece(strength, armorChance, StarterGameCatalog.LeatherCap, StarterGameCatalog.IronHelmet, StarterGameCatalog.CrystalCrown, ref rng);
        ushort chestId = RollArmorPiece(strength, armorChance, StarterGameCatalog.LeatherTunic, StarterGameCatalog.IronChestplate, StarterGameCatalog.CrystalRobe, ref rng);
        ushort legsId = RollArmorPiece(strength, armorChance * 0.85f, StarterGameCatalog.LeatherGreaves, StarterGameCatalog.IronLeggings, StarterGameCatalog.IronLeggings, ref rng);
        ushort feetId = RollArmorPiece(strength, armorChance * 0.85f, StarterGameCatalog.LeatherBoots, StarterGameCatalog.IronBoots, StarterGameCatalog.IronBoots, ref rng);

        // Death Knight elites/champions always carry at least a chestplate.
        if (archetypeId == WorldActorCatalog.DeathKnight && rank >= MonsterRank.Veteran && chestId == 0)
        {
            chestId = (ushort)(strength >= 12 ? StarterGameCatalog.IronChestplate : StarterGameCatalog.LeatherTunic);
        }

        float bonusDamage = 0f;
        float bonusDefense = 0f;
        float bonusHealth = 0f;

        if (items is not null)
        {
            if (weaponId != 0 && items.TryGet(weaponId, out ItemCatalogEntry? weapon) && weapon is not null)
            {
                bonusDamage += MathF.Round(weapon.BaseDamage * 0.35f, 1);
            }

            AccumulateArmorStats(items, headId, ref bonusDefense, ref bonusHealth);
            AccumulateArmorStats(items, chestId, ref bonusDefense, ref bonusHealth);
            AccumulateArmorStats(items, legsId, ref bonusDefense, ref bonusHealth);
            AccumulateArmorStats(items, feetId, ref bonusDefense, ref bonusHealth);
        }

        return new MonsterEquipmentLoadout(headId, chestId, legsId, feetId, weaponId, weaponUpgrade, bonusDamage, bonusDefense, bonusHealth);
    }

    /// <summary>Gets whether <paramref name="archetypeId"/> is a humanoid fighter that supports rolled equipment.</summary>
    public static bool SupportsRandomGear(ushort archetypeId) =>
        archetypeId is WorldActorCatalog.DeathKnight or WorldActorCatalog.SkeletonArcher or WorldActorCatalog.OrcWarlord;

    /// <summary>Picks one equipped item ID from <paramref name="loadout"/> for an ultra-rare drop.</summary>
    public static uint PickRandomEquippedItem(in MonsterEquipmentLoadout loadout, ref DeterministicRandom rng)
    {
        Span<ushort> pool = stackalloc ushort[5];
        int count = 0;
        if (loadout.WeaponId != 0)
        {
            pool[count++] = loadout.WeaponId;
        }

        if (loadout.HeadId != 0)
        {
            pool[count++] = loadout.HeadId;
        }

        if (loadout.ChestId != 0)
        {
            pool[count++] = loadout.ChestId;
        }

        if (loadout.LegsId != 0)
        {
            pool[count++] = loadout.LegsId;
        }

        if (loadout.FeetId != 0)
        {
            pool[count++] = loadout.FeetId;
        }

        return count == 0 ? 0U : pool[rng.NextInt(0, count)];
    }

    private static ushort RollSword(int strength, ref DeterministicRandom rng)
    {
        float roll = rng.NextFloat();
        if (strength >= 16)
        {
            return roll < 0.72f ? (ushort)StarterGameCatalog.IronSword : CopperSword;
        }

        if (strength >= 8)
        {
            if (roll < 0.30f)
            {
                return (ushort)StarterGameCatalog.IronSword;
            }

            if (roll < 0.85f)
            {
                return CopperSword;
            }

            return WoodSword;
        }

        return roll < 0.35f ? CopperSword : WoodSword;
    }

    private static ushort RollArmorPiece(int strength, float chance, uint leatherId, uint ironId, uint crystalId, ref DeterministicRandom rng)
    {
        if (rng.NextFloat() >= chance)
        {
            return 0;
        }

        float tierRoll = rng.NextFloat();
        if (strength >= 24 && tierRoll < 0.25f)
        {
            return (ushort)crystalId;
        }

        if (strength >= 12)
        {
            float ironProb = Math.Clamp((strength - 9) * 0.06f, 0.20f, 0.85f);
            return tierRoll < ironProb ? (ushort)ironId : (ushort)leatherId;
        }

        return (ushort)leatherId;
    }

    private static void AccumulateArmorStats(ItemCatalog items, ushort itemId, ref float bonusDefense, ref float bonusHealth)
    {
        if (itemId != 0 && items.TryGet(itemId, out ItemCatalogEntry? armor) && armor is not null)
        {
            bonusDefense += MathF.Round(armor.ArmorDefense * 0.45f, 1);
            bonusHealth += MathF.Round(armor.BonusHealth * 0.45f, 1);
        }
    }
}
