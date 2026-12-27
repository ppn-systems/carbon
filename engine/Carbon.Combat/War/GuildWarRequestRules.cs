// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.GuildWars;
using Carbon.Contracts.Social.Guilds;
using Carbon.Social.Guilds;

namespace Carbon.Combat.War;

/// <summary>
/// What a guild member may ask of their guild's war, and which refusal comes first. Leaving the field is not asked here:
/// it works for a fighter who is already out of the guild.
/// </summary>
public static class GuildWarRequestRules
{
    /// <summary>Judges one request.</summary>
    /// <param name="action">What is asked.</param>
    /// <param name="rank">Rank of the member who asks.</param>
    /// <param name="closing">Whether the server is stopping: nothing new is declared or joined.</param>
    /// <param name="open">Phase of the guild's open war; <see cref="GuildWarPhase.None"/> without one.</param>
    /// <param name="side">Side of the guild in that war.</param>
    /// <param name="namesGuild">Whether the request names a guild: declining one names its challenger.</param>
    /// <param name="unfit">Whether the member may not fight as they are.</param>
    public static (GuildWarStep Step, GuildWarResult Refusal) Judge(
        GuildWarAction action, GuildRank rank, bool closing, GuildWarPhase open, int side, bool namesGuild, bool unfit)
    {
        if (closing && action is GuildWarAction.Challenge or GuildWarAction.Accept or GuildWarAction.SignUp)
        {
            return Refused(GuildWarResult.Busy);
        }

        return action switch
        {
            GuildWarAction.Challenge => !GuildPermissions.CanStartWar(rank) ? Refused(GuildWarResult.NotOfficer)
                : open != GuildWarPhase.None ? Refused(GuildWarResult.Busy)
                : Taken(GuildWarStep.Challenge),
            GuildWarAction.Accept or GuildWarAction.Decline => !GuildPermissions.CanAnswerWar(rank) ? Refused(GuildWarResult.NotOfficer)
                : open != GuildWarPhase.Challenged ? Refused(GuildWarResult.NotFound)
                : side == 1 ? Taken(action == GuildWarAction.Accept ? GuildWarStep.Accept : GuildWarStep.Decline)
                : action == GuildWarAction.Decline && !namesGuild ? Taken(GuildWarStep.Withdraw)
                : Refused(GuildWarResult.NotFound),
            GuildWarAction.SignUp => open != GuildWarPhase.SignUp ? Refused(GuildWarResult.NotFound)
                : unfit ? Refused(GuildWarResult.Busy)
                : Taken(GuildWarStep.SignUp),
            GuildWarAction.Leave => open == GuildWarPhase.SignUp ? Taken(GuildWarStep.SignOff) : Refused(GuildWarResult.NotFound),
            GuildWarAction.None => Refused(GuildWarResult.NotFound),
            _ => Refused(GuildWarResult.NotFound),
        };
    }

    private static (GuildWarStep, GuildWarResult) Taken(GuildWarStep step) => (step, GuildWarResult.None);

    private static (GuildWarStep, GuildWarResult) Refused(GuildWarResult refusal) => (GuildWarStep.None, refusal);
}
