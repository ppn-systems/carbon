// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core.Time;
using Carbon.Application.World.War.Arena;
using Carbon.Contracts.Social.GuildWars;

namespace Carbon.Application.World.War.Matches;

/// <summary>
/// One tick of every war: orders who does what. Call under the war world's lock. Allocation-free while wars are fought.
/// </summary>
/// <param name="matches">The wars of this world.</param>
/// <param name="standing">Whether they still belong.</param>
/// <param name="phases">What each phase asks for.</param>
/// <param name="wayHome">Fighters who have not left yet.</param>
/// <param name="telling">The status of each second.</param>
/// <param name="ticks">The current tick.</param>
internal sealed class GuildWarRound(
    GuildWarMatches matches, GuildWarStanding standing, GuildWarPhases phases, GuildWarWayHome wayHome, GuildWarTelling telling, WorldTicks ticks)
{
    /// <summary>Runs every war one tick.</summary>
    public void TickLocked()
    {
        bool second = ticks.IsWholeSecond;
        for (int i = matches.Count - 1; i >= 0; i--)
        {
            GuildWarMatch match = matches[i];
            if (second && match.War.Phase != GuildWarPhase.Ended)
            {
                standing.Review(match);
            }

            // An ended war is only cleared: the way home is asked for there, and nobody is told each second.
            bool ended = match.War.Phase == GuildWarPhase.Ended;
            phases.Advance(match);
            if (ended)
            {
                continue;
            }

            wayHome.AskAgain(match);
            if (second && match.War.Phase != GuildWarPhase.Ended)
            {
                telling.Send(match);
            }
        }
    }
}
