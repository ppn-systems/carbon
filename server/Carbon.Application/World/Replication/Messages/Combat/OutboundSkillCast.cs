// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Application.World.Replication.Messages.Combat;

internal readonly record struct OutboundSkillCast(
    int RecipientsOffset,
    int RecipientsCount,
    ulong CasterNetworkId,
    byte AbilitySlot,
    float AimX,
    float AimY,
    byte SkillRank = 1);
