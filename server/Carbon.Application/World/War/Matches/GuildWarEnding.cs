// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Players;
using Carbon.Application.World.War.Arena;

namespace Carbon.Application.World.War.Matches;

/// <summary>What the end of a war does to the field. Only used under the war world's lock.</summary>
/// <param name="bodies">Stops the fighters.</param>
/// <param name="telling">Tells both guilds.</param>
/// <param name="results">Finishes a fought war.</param>
/// <param name="ticks">The current tick.</param>
/// <param name="won">Hears a fighter on the winning side (ADR-108).</param>
internal sealed class GuildWarEnding(
    WarBodies bodies, GuildWarTelling telling, GuildWarResults results, WorldTicks ticks, Action<PlayerState> won)
{
    /// <summary>Ends a fought war: <paramref name="forfeitWinner"/> is the only side still there, or -1 to let the score decide.</summary>
    public void Finish(GuildWarMatch match, int forfeitWinner)
    {
        if (results.Finish(match.War, forfeitWinner, ticks.Now))
        {
            this.Conclude(match);
        }
    }

    /// <summary>A war has just ended: its fighters stand still, without effects, and everyone hears.</summary>
    public void Conclude(GuildWarMatch match)
    {
        for (int side = 0; side < 2; side++)
        {
            for (int i = 0; i < match.Sides[side].Count; i++)
            {
                WarFighter fighter = match.Sides[side].Fighters[i]!;
                fighter.DownUntilTick = 0UL;
                bodies.ClearEffects(fighter.State);
                bodies.Stop(fighter.State);
                if (side == match.War.Winner)
                {
                    won(fighter.State);
                }
            }
        }

        telling.Send(match);
    }
}
