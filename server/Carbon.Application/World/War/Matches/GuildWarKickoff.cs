// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core.Time;
using Carbon.Application.World.War.Arena;
using Carbon.Contracts.Social.GuildWars;

namespace Carbon.Application.World.War.Matches;

/// <summary>Begins the fight once the wait in the camps is over. Only used under the war world's lock.</summary>
/// <param name="bodies">Stands the fighters up in their camps.</param>
/// <param name="wayHome">Sends home those who are too many.</param>
/// <param name="telling">Tells what changed.</param>
/// <param name="ending">Ends a war that has too few fighters.</param>
/// <param name="ticks">The current tick.</param>
internal sealed class GuildWarKickoff(
    WarBodies bodies, GuildWarWayHome wayHome, GuildWarTelling telling, GuildWarEnding ending, WorldTicks ticks)
{
    /// <summary>Begins the fight once the wait in the camps is over.</summary>
    public void Start(GuildWarMatch match)
    {
        if (!match.War.Start(match.Sides[0].Count, match.Sides[1].Count, ticks.Now, out (int First, int Second) fielded))
        {
            return;
        }

        if (match.War.Phase == GuildWarPhase.Ended)
        {
            ending.Conclude(match);
            return;
        }

        for (int side = 0; side < 2; side++)
        {
            int keep = side == 0 ? fielded.First : fielded.Second;
            for (int i = 0; i < match.Sides[side].Count; i++)
            {
                WarFighter fighter = match.Sides[side].Fighters[i]!;
                if (i < keep)
                {
                    bodies.Stand(fighter);
                }
                else if (!fighter.Leaving)
                {
                    wayHome.LeaveLocked(fighter);
                    _ = telling.Refuse(fighter.State.Session.ConnectionId, GuildWarResult.TeamFull);
                }
            }
        }

        telling.Send(match);
    }
}
