// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Networking.Core.Entities;

/// <summary>What one figure wears and holds, as the server told it: at its spawn and whenever it changed.</summary>
internal readonly record struct FigureOutfit(
    ushort HeadId,
    ushort ChestId,
    ushort LegsId,
    ushort FeetId,
    ushort WeaponId,
    byte WeaponUpgradeLevel,
    byte WeaponEnchantLines,
    ArmorVfx Armor)
{
    public static FigureOutfit Of(EntityEnteredViewEvent pkt) => new(
        pkt.EquippedHeadId,
        pkt.EquippedChestId,
        pkt.EquippedLegsId,
        pkt.EquippedFeetId,
        pkt.EquippedWeaponId,
        pkt.WeaponUpgradeLevel,
        pkt.WeaponEnchantLines,
        new ArmorVfx(
            pkt.HeadUpgradeLevel, pkt.HeadEnchantGlow, pkt.ChestUpgradeLevel, pkt.ChestEnchantGlow,
            pkt.LegsUpgradeLevel, pkt.LegsEnchantGlow, pkt.FeetUpgradeLevel, pkt.FeetEnchantGlow));

    public static FigureOutfit Of(EntityEquipmentChangedEvent pkt) => new(
        pkt.EquippedHeadId,
        pkt.EquippedChestId,
        pkt.EquippedLegsId,
        pkt.EquippedFeetId,
        pkt.EquippedWeaponId,
        pkt.WeaponUpgradeLevel,
        pkt.WeaponEnchantLines,
        new ArmorVfx(
            pkt.HeadUpgradeLevel, pkt.HeadEnchantGlow, pkt.ChestUpgradeLevel, pkt.ChestEnchantGlow,
            pkt.LegsUpgradeLevel, pkt.LegsEnchantGlow, pkt.FeetUpgradeLevel, pkt.FeetEnchantGlow));
}
