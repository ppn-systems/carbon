// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using Carbon.Abstractions.Social.Parties;
using Carbon.Application.World.Players;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Parties;

/// <summary>A member's condition as the party frame shows it (ADR-101 D7). It takes the world's lock itself.</summary>
internal sealed class PartyVitals(Lock gate, PlayerRegistry players, WorldSimulation simulation, string worldId)
{
    /// <summary>Reads one player's condition; false for a connection that has no body in this world.</summary>
    public bool TryRead(ulong connectionId, out PartyVitalsSnapshot vitals)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) ||
                !simulation.Entities.IsAlive(state.Entity) ||
                !simulation.Entities.HasTransform(state.Entity) ||
                !simulation.Entities.HasHealth(state.Entity))
            {
                vitals = default;
                return false;
            }

            Vector2 position = simulation.Entities.GetTransform(state.Entity).Position;
            HealthComponent health = simulation.Entities.GetHealth(state.Entity);
            vitals = new PartyVitalsSnapshot(
                (int)MathF.Ceiling(health.Current),
                (int)MathF.Ceiling(health.Max),
                (int)state.CurrentMana,
                (int)state.Stats.MaxMana,
                state.Power,
                (int)position.X,
                (int)position.Y,
                worldId,
                state.IsDead);
            return true;
        }
    }
}
