// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Snapshots.Combat;

namespace Carbon.Application.World.Replication.Messages.Combat;

internal readonly record struct OutboundCombatHit(int RecipientsOffset, int RecipientsCount, CombatHitSnapshot Hit);
