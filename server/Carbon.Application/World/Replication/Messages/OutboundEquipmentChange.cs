// Copyright (c) 2026 PPN Systems. All rights reserved.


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
    byte WeaponEnchantLines = 0);
