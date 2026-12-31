// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Duels;
using Carbon.Application.World.Players;
using Carbon.Application.World.War.Arena;

namespace Carbon.Application.World.Bouts;

/// <summary>A fighter was brought down: a duel is lost, a guild war fighter goes down for a while. Call under the world lock.</summary>
internal sealed class BoutDefeat(DuelService duels, WarfieldService war)
{
    public void DefeatLocked(PlayerState state, bool byEnemy)
    {
        if (state.Bout is DuelFighter)
        {
            duels.DefeatLocked(state);
        }
        else
        {
            war.DownLocked(state, byEnemy);
        }
    }
}
