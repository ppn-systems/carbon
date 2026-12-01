// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.VectorArt.Characters;

/// <summary>
/// Read-only visual loadout passed to <see cref="VectorRigRenderer"/> to composite equipped armor pieces
/// and enhanced weapons directly onto an articulated character rig's skeleton bones. <c>WeaponEnchantLines</c> is the held
/// weapon's enchant line count, which adds a pixel glint at its tip (ADR-052).
/// </summary>
public readonly record struct VisualEquipmentLoadout(
    ushort HeadId = 0,
    ushort ChestId = 0,
    ushort LegsId = 0,
    ushort FeetId = 0,
    ushort WeaponId = 0,
    byte WeaponUpgradeLevel = 0,
    byte WeaponEnchantLines = 0);
