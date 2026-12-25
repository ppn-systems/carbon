// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Progression.Modes;

namespace Carbon.Application.World.Creative;

/// <summary>Flight with no clipping, which a creative player turns on and off (ADR-078).</summary>
internal sealed class CreativeFlight(Lock gate, PlayerRegistry players, CreativeSwitch change)
{
    /// <summary>Starts or ends the flight of the player of <paramref name="connectionId"/>.</summary>
    public OpStatus TrySet(ulong connectionId, bool flying)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead || !state.IsCreative)
            {
                return OpStatus.Forbidden;
            }

            change.ApplyLocked(state, new CreativeStanding(true, flying));
        }

        return OpStatus.Ok;
    }
}
