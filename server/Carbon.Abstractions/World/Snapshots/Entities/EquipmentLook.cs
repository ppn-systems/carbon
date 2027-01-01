// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.World.Snapshots.Entities;

/// <summary>What other players see a player wear and hold, as replicated by <c>EntityEquipmentChangedEvent</c>.</summary>
public readonly record struct EquipmentLook(
    ulong NetworkId,
    ushort HeadId,
    ushort ChestId,
    ushort LegsId,
    ushort FeetId,
    ushort WeaponId,
    byte WeaponUpgrade,
    ulong Power,
    float MaxHealth,
    byte WeaponEnchantLines = 0,
    ArmorVfxSnapshot ArmorFx = default);
