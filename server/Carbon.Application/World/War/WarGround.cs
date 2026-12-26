// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.StatusEffects;
using Carbon.Simulation.World;
using Carbon.Application.World.Hosting;

namespace Carbon.Application.World.War;

/// <summary>The parts of the battlefield world a war is fought on.</summary>
internal sealed record WarGround(
    PlayerRegistry Players,
    WorldSimulation Simulation,
    StatusEffectService StatusEffects,
    PlayerProtection Protection,
    OutboundTickBuffer Outbound,
    WorldTicks Ticks,
    float TileSize);
