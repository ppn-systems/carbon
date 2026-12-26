// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Players;
using Carbon.Maps.Rift;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Rift;

/// <summary>One tick of the members who are here: the respawn, their room and what the rules do to them.</summary>
internal sealed class RiftMemberStep(
    RiftRuns runs,
    PlayerRegistry players,
    RiftBodies bodies,
    RiftModifierEffects effects,
    WorldSimulation simulation,
    ArenaTicks ticks)
{
    /// <summary>Gets whether any member is here. Call under the world lock.</summary>
    public bool AnyPresent(RiftRun run)
    {
        foreach (RiftMember member in run.Members)
        {
            if (!member.IsGone && players.ContainsConnection(member.ConnectionId))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Steps each member who is here. Call under the world lock.</summary>
    public void Step(RiftRun run, bool second)
    {
        foreach (RiftMember member in run.Members)
        {
            if (!member.IsGone && member.ConnectionId != 0UL && players.TryGetByConnection(member.ConnectionId, out PlayerState? state))
            {
                this.Step(run, member, state, second);
            }
        }

        effects.MembersDone(run);
    }

    private void Step(RiftRun run, RiftMember member, PlayerState state, bool second)
    {
        bool won = run.Stage == RiftStage.Farewell;
        if (won && (state.IsDead || member.RespawnTick != 0UL))
        {
            this.StandUp(member, state);
        }
        else if (member.RespawnTick != 0UL)
        {
            if (ticks.Now >= member.RespawnTick)
            {
                this.StandUp(member, state);
            }
            else if (!state.IsDead)
            {
                bodies.LayDown(state); // Reconnecting does not shorten the wait.
            }
        }

        Vector2 position = simulation.Entities.GetTransform(state.Entity).Position;
        if (!runs.TryGetRoomAt(position, out int zone, out int room) || zone != run.Zone || room != run.Room)
        {
            (int x, int y) = RiftArenaLayout.GetEntryTile(run.Zone, run.Room, Array.IndexOf(run.Members, member));
            simulation.EnqueueCommand(SimulationCommand.Teleport(state.Entity, new Vector2((x + 0.5f) * runs.TileSize, (y + 0.5f) * runs.TileSize)));
            return;
        }

        if (state.IsDead || won)
        {
            member.LastHealth = -1f;
            return;
        }

        effects.MemberTick(run, member, state, position, second);
        member.LastHealth = simulation.Entities.GetHealth(state.Entity).Current;
    }

    private void StandUp(RiftMember member, PlayerState state)
    {
        member.RespawnTick = 0UL;
        member.LastHealth = -1f;
        bodies.Raise(state);
    }
}
