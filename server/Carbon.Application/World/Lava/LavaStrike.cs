// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Needs;
using Carbon.Application.World.Death;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Replication;
using Carbon.Application.World.StatusEffects;

namespace Carbon.Application.World.Lava;

/// <summary>What one share of the lava's harm goes through.</summary>
internal sealed record LavaStrike(
    DuelService Duels, BlowInterruption Blows, StatusEffectService StatusEffects, CombatAnnouncer Announcer, PlayerDeath Death);
