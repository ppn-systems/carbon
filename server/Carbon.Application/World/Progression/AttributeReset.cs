// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Progression;

/// <summary>Gives a character their potential back for one reset elixir (ADR-081).</summary>
internal sealed class AttributeReset(
    Lock gate,
    PlayerRegistry players,
    WorldSimulation simulation,
    AttributeAllocation attributes,
    ResetElixirs elixirs,
    ResetNews news)
{
    /// <summary>Resets every spent attribute point; takes the world lock.</summary>
    public OpStatus TryCharacterRespec(ulong connectionId)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !simulation.Entities.IsAlive(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            if (state.Progression.GetTotalSpentAttributePoints() == 0)
            {
                return OpStatus.Conflict;
            }

            ushort elixirSlot = ushort.MaxValue;
            uint elixirItemId = 0U;
            if (!state.IsCreative && !elixirs.TryFind(state, out elixirSlot, out elixirItemId))
            {
                return OpStatus.NotFound;
            }

            OpStatus resetStatus = attributes.TryReset(state, out _);
            if (resetStatus != OpStatus.Ok)
            {
                return resetStatus;
            }

            if (!state.IsCreative)
            {
                elixirs.Consume(state, elixirSlot, elixirItemId);
            }

            news.Show(state);
        }

        return OpStatus.Ok;
    }
}
