// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Application.World.Replication.Messages;

internal readonly record struct OutboundEquipmentChange(
    int RecipientsOffset,
    int RecipientsCount,
    ulong NetworkId,
    ushort HeadId,
    ushort ChestId,
    ushort LegsId,
    ushort FeetId,
    ushort WeaponId,
    byte WeaponUpgrade,
    ushort Level,
    float MaxHealth,
    byte WeaponEnchantLines = 0,
    ArmorVfxSnapshot ArmorFx = default,
    ushort EquippedTitleId = 0);
