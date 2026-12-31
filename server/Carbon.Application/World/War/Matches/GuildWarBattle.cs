// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core.Time;
using Carbon.Application.World.War.Diplomacy;
using Carbon.Combat.War;
using Carbon.Contracts.Social.GuildWars;

namespace Carbon.Application.World.War.Matches;

/// <summary>A war being fought, a tick at a time. Only used under the war world's lock. Allocation-free.</summary>
/// <param name="fighters">Stands fighters up.</param>
/// <param name="flags">The flags.</param>
/// <param name="muster">Forgets and calls back dropped fighters.</param>
/// <param name="ending">Ends the war.</param>
/// <param name="ticks">The current tick.</param>
internal sealed class GuildWarBattle(
    GuildWarFighters fighters, GuildWarFlags flags, GuildWarMuster muster, GuildWarEnding ending, WorldTicks ticks)
{
    /// <summary>Fights one tick.</summary>
    public void Fight(GuildWarMatch match)
    {
        GuildWar war = match.War;
        bool forfeited = war.CountForfeit(Present(match.Sides[0]), Present(match.Sides[1]), ticks.Now, out int loneSide);
        if (war.Phase == GuildWarPhase.Ended)
        {
            ending.Conclude(match);
            return;
        }

        if (loneSide < 0 && ticks.IsWholeSecond)
        {
            muster.ForgetReturned(match, ticks.Now);
        }

        if (forfeited)
        {
            ending.Finish(match, loneSide);
            return;
        }

        if (loneSide >= 0 && ticks.IsWholeSecond)
        {
            muster.CallBack(match, 1 - loneSide);
        }

        fighters.StandUpDue(match);
        flags.Step(match, ticks.Rate);
        war.Board.StepPoints(ticks.Rate);
        if (war.IsDecided(ticks.Now))
        {
            ending.Finish(match, loneSide);
        }
    }

    // Fighters on the field who are not on the way out.
    private static int Present(GuildWarSide side)
    {
        int count = 0;
        for (int i = 0; i < side.Count; i++)
        {
            count += side.Fighters[i]!.Leaving ? 0 : 1;
        }

        return count;
    }
}
