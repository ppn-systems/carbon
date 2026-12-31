// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Application.World.Replication.Messages.Combat;

internal readonly record struct OutboundCombatHit(
    int RecipientsOffset,
    int RecipientsCount,
    ulong AttackerNetworkId,
    ulong DefenderNetworkId,
    float Damage,
    float RemainingHealth,
    bool IsCritical,
    bool IsKilled,
    ushort StatusEffectId = 0,
    byte StatusEffectLevel = 0);
