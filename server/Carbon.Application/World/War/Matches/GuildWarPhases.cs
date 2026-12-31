// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core.Time;
using Carbon.Application.World.War.Arena;
using Carbon.Application.World.War.Diplomacy;
using Carbon.Contracts.Social.GuildWars;

namespace Carbon.Application.World.War.Matches;

/// <summary>Hands a war to whoever does what its phase asks for this tick. Only used under the war world's lock.</summary>
/// <param name="diplomacy">An open challenge runs out.</param>
/// <param name="muster">A closed sign-up is mustered.</param>
/// <param name="kickoff">The wait in the camps ends.</param>
/// <param name="battle">The fight goes on.</param>
/// <param name="wayHome">An ended war is cleared.</param>
/// <param name="ticks">The current tick.</param>
internal sealed class GuildWarPhases(
    GuildWarDiplomacy diplomacy, GuildWarMuster muster, GuildWarKickoff kickoff, GuildWarBattle battle, GuildWarWayHome wayHome,
    WorldTicks ticks)
{
    /// <summary>Advances one war.</summary>
    public void Advance(GuildWarMatch match)
    {
        switch (match.War.Phase)
        {
            case GuildWarPhase.Challenged:
                diplomacy.Expire(match);
                break;
            case GuildWarPhase.SignUp:
                if (match.War.Muster(ticks.Now))
                {
                    muster.Close(match);
                }

                break;
            case GuildWarPhase.Deploying:
                kickoff.Start(match);
                break;
            case GuildWarPhase.Fighting:
                battle.Fight(match);
                break;
            case GuildWarPhase.Ended:
                wayHome.Clear(match);
                break;
            case GuildWarPhase.None:
            default:
                break;
        }
    }
}
