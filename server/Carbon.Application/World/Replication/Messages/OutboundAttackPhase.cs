// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;

namespace Carbon.Application.World.Replication.Messages;

internal readonly record struct OutboundAttackPhase(int RecipientsOffset, int RecipientsCount, AttackPhaseSnapshot Snapshot);
