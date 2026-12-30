// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Duels;
using Carbon.Application.World.Players;
using Carbon.Application.World.War.Arena;

namespace Carbon.Application.World.Admin;

/// <summary>Takes a player out of whatever fight holds them. Call under the world lock.</summary>
internal sealed class BoutExits(DuelService duels, WarfieldService warfield)
{
    public void LeaveBout(PlayerState state)
    {
        duels.CancelLocked(state);

        // ADR-097: an admin act on a fighter sends them home first.
        if (state.Bout is WarFighter fighter)
        {
            warfield.War!.WayHome.LeaveLocked(fighter);
        }
    }
}
