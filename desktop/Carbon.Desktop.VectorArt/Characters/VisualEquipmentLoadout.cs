// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>
/// Read-only visual loadout passed to <see cref="VectorRigRenderer"/> to composite equipped armor pieces
/// and enhanced weapons directly onto an articulated character rig's skeleton bones. <c>WeaponUpgradeLevel</c> drives the
/// forge sheen on the held weapon and <c>WeaponEnchantLines</c> is its packed <c>EnchantGlow</c> (line count and dominant
/// category), which draws the enchant aura around it; <c>ArmorFx</c> does the same for worn armour (prompt #19).
/// </summary>
public readonly record struct VisualEquipmentLoadout(
    ushort HeadId = 0,
    ushort ChestId = 0,
    ushort LegsId = 0,
    ushort FeetId = 0,
    ushort WeaponId = 0,
    byte WeaponUpgradeLevel = 0,
    byte WeaponEnchantLines = 0,
    ArmorVfx ArmorFx = default);
