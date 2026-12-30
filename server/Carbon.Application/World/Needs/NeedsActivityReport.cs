// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Players.Steps;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Needs;

/// <summary>Tells the needs step what a player does now. Call under the world lock.</summary>
internal sealed class NeedsActivityReport(WorldSimulation simulation, NeedsService needs, IWorldClock clock, ushort tickRate) : IActivityReport
{
    private const float FightingWindowSeconds = 6f;

    public void ReportLocked(PlayerState state, bool isSprinting)
    {
        bool isMoving = BodyMotion.IsMoving(simulation, state);
        bool isFighting = state.IsInCombat(clock.CurrentTick, tickRate, FightingWindowSeconds);

        // Swimming and diving (ADR-032) tire and hunger like the swimming activity of needs.json.
        needs.SetActivity(state.Entity, state.RestMode, isFighting, isSprinting, isMoving, isSwimming: state.SwimState >= SwimState.Swimming);
    }
}
