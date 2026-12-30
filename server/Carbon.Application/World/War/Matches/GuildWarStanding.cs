// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.World.Core.Time;
using Carbon.Combat.War;
using Carbon.Contracts.Social.GuildWars;

namespace Carbon.Application.World.War.Matches;

/// <summary>
/// Whether a war and its fighters still belong: a guild that is gone calls its war off, a fighter out of the guild is
/// sent home. Looked at once a second, under the war world's lock.
/// </summary>
/// <param name="roster">Which guilds still exist.</param>
/// <param name="fighters">Throws out former members.</param>
/// <param name="ending">Ends a war that was called off.</param>
/// <param name="ticks">The current tick.</param>
internal sealed class GuildWarStanding(IGuildWarRoster roster, GuildWarFighters fighters, GuildWarEnding ending, WorldTicks ticks)
{
    /// <summary>Looks at one war.</summary>
    public void Review(GuildWarMatch match)
    {
        GuildWar war = match.War;
        if ((!roster.TryGetGuild(war.GuildId(0), out _) || !roster.TryGetGuild(war.GuildId(1), out _)) && war.Cancel(ticks.Now))
        {
            ending.Conclude(match);
        }

        if (war.Phase is GuildWarPhase.Deploying or GuildWarPhase.Fighting)
        {
            fighters.EjectFormerMembers(match);
        }
    }
}
