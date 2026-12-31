// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core.Time;
using Carbon.Application.World.War.Matches;
using Carbon.Combat.War;

namespace Carbon.Application.World.War.Arena;

/// <summary>
/// The way out of a war: walking off the field, asking again until the move happens, and clearing a war that is over. Only
/// used under the war world's lock.
/// </summary>
/// <param name="matches">The wars of this world.</param>
/// <param name="departures">Takes the moves home.</param>
/// <param name="ticks">Times the tries.</param>
internal sealed class GuildWarWayHome(GuildWarMatches matches, GuildWarDepartures departures, WorldTicks ticks)
{
    /// <summary>A fighter walks out: they are sent home and cannot come back.</summary>
    public void LeaveLocked(WarFighter fighter)
    {
        if (fighter.Leaving)
        {
            return;
        }

        fighter.Leaving = true;
        _ = fighter.Match.War.SignUps.StrikeOff(fighter.Side, fighter.State.SourceCharacter.Id);
        this.Ask(fighter);
    }

    /// <summary>Asks again for every fighter of a war who is on the way out and still here.</summary>
    public void AskAgain(GuildWarMatch match)
    {
        ulong now = ticks.Now;
        for (int side = 0; side < 2; side++)
        {
            for (int i = 0; i < match.Sides[side].Count; i++)
            {
                WarFighter fighter = match.Sides[side].Fighters[i]!;
                if (fighter.Leaving && now - fighter.ReturnAskedTick >= ticks.Of(GuildWarRules.ReturnRetrySeconds))
                {
                    this.Ask(fighter);
                }
            }
        }
    }

    /// <summary>Once the result has been shown, sends everyone home and drops the war when they are gone.</summary>
    public void Clear(GuildWarMatch match)
    {
        if (!match.War.IsOver(ticks.Now))
        {
            return;
        }

        for (int side = 0; side < 2; side++)
        {
            for (int i = 0; i < match.Sides[side].Count; i++)
            {
                match.Sides[side].Fighters[i]!.Leaving = true;
            }
        }

        this.AskAgain(match);
        if (match.War.CanBeForgotten(match.Sides[0].Count + match.Sides[1].Count, ticks.Now))
        {
            matches.Remove(match);
        }
    }

    private void Ask(WarFighter fighter)
    {
        fighter.ReturnAskedTick = ticks.Now;
        departures.Add(new GuildWarMove(
            fighter.Match.War.Id,
            fighter.State.SourceCharacter.Id,
            fighter.State.Session.ConnectionId,
            fighter.Match.War.Arena,
            fighter.Side,
            fighter.Home));
    }
}
