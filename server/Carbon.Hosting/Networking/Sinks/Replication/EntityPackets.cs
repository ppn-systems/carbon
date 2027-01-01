// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Contracts.Entities.Presence.S2C;

namespace Carbon.Hosting.Networking.Sinks.Replication;

/// <summary>Writes a spawn, and the worn-armour fields that two packets share, into a leased packet.</summary>
internal static class EntityPackets
{
    /// <summary>Writes every field of a spawn.</summary>
    internal static void Fill(EntityEnteredViewEvent pkt, in EntitySpawnSnapshot spawn)
    {
        pkt.NetworkId = spawn.NetworkId;
        pkt.Kind = spawn.Kind;
        pkt.ArchetypeId = spawn.ArchetypeId;
        pkt.Name = spawn.Name;
        pkt.PositionX = spawn.PositionX;
        pkt.PositionY = spawn.PositionY;
        pkt.VelocityX = spawn.VelocityX;
        pkt.VelocityY = spawn.VelocityY;
        pkt.Radius = spawn.Radius;
        pkt.CurrentHealth = spawn.CurrentHealth;
        pkt.MaxHealth = spawn.MaxHealth;
        pkt.EquippedHeadId = spawn.EquippedHeadId;
        pkt.EquippedChestId = spawn.EquippedChestId;
        pkt.EquippedLegsId = spawn.EquippedLegsId;
        pkt.EquippedFeetId = spawn.EquippedFeetId;
        pkt.EquippedWeaponId = spawn.EquippedWeaponId;
        pkt.Level = spawn.Level;
        pkt.LootCount = spawn.LootCount;
        pkt.WeaponUpgradeLevel = spawn.WeaponUpgradeLevel;
        pkt.LootCurrency = spawn.LootCurrency;
        pkt.LootOwnerNetworkId = spawn.LootOwnerNetworkId;
        pkt.LootProtectionMs = spawn.LootProtectionMs;
        pkt.RaceId = spawn.Look.RaceId;
        pkt.BodyType = spawn.Look.BodyType;
        pkt.AppearanceOptions = spawn.Look.ToOptionArray(pkt.AppearanceOptions);
        pkt.MonsterRank = spawn.MonsterRank;
        pkt.WeaponEnchantLines = spawn.WeaponEnchantLines;
        ArmorVfxSnapshot spawnFx = spawn.ArmorFx;
        FillArmorFx(pkt, in spawnFx);
        pkt.VisualEffects = spawn.VisualEffects;
        pkt.Power = spawn.Power;
        pkt.IsHostile = spawn.IsHostile;
    }

    /// <summary>Copies the worn-armour forge levels and glows onto an equipment broadcast (ADR-055).</summary>
    internal static void FillArmorFx(EntityEquipmentChangedEvent pkt, in ArmorVfxSnapshot fx)
    {
        pkt.HeadUpgradeLevel = fx.HeadLevel;
        pkt.ChestUpgradeLevel = fx.ChestLevel;
        pkt.LegsUpgradeLevel = fx.LegsLevel;
        pkt.FeetUpgradeLevel = fx.FeetLevel;
        pkt.HeadEnchantGlow = fx.HeadGlow;
        pkt.ChestEnchantGlow = fx.ChestGlow;
        pkt.LegsEnchantGlow = fx.LegsGlow;
        pkt.FeetEnchantGlow = fx.FeetGlow;
    }

    /// <summary>Copies the worn-armour forge levels and glows onto a spawn (ADR-055).</summary>
    internal static void FillArmorFx(EntityEnteredViewEvent pkt, in ArmorVfxSnapshot fx)
    {
        pkt.HeadUpgradeLevel = fx.HeadLevel;
        pkt.ChestUpgradeLevel = fx.ChestLevel;
        pkt.LegsUpgradeLevel = fx.LegsLevel;
        pkt.FeetUpgradeLevel = fx.FeetLevel;
        pkt.HeadEnchantGlow = fx.HeadGlow;
        pkt.ChestEnchantGlow = fx.ChestGlow;
        pkt.LegsEnchantGlow = fx.LegsGlow;
        pkt.FeetEnchantGlow = fx.FeetGlow;
    }
}
