// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Application.World.War.Matches;
using Carbon.Combat.War;
using Carbon.Contracts.Social.Notices;
using Carbon.Social.Guilds;

namespace Carbon.Application.World.War.Diplomacy;

/// <summary>The Accept/Decline lines guild wars raise. Filled under the war world's lock, raised after the tick.</summary>
/// <param name="roster">Who of a guild is online.</param>
internal sealed class GuildWarOffers(IGuildWarRoster roster)
{
    private readonly Queue<Offer> _offers = new();
    private readonly List<GuildWarMember> _online = new(64);

    /// <summary>Takes the next line to raise (call outside the world lock).</summary>
    public bool TryTake(out Offer offer) => _offers.TryDequeue(out offer);

    /// <summary>Asks whoever speaks for the challenged guild.</summary>
    public void Challenge(List<GuildWarMember> challenged, in GuildWarGuild challenger)
    {
        for (int i = 0; i < challenged.Count; i++)
        {
            if (GuildPermissions.CanAnswerWar(challenged[i].Rank))
            {
                this.Challenge(challenged[i].ConnectionId, challenger);
            }
        }
    }

    /// <summary>Raises the challenge for one player, again when their answer used up the line and the challenge stays open.</summary>
    public void Challenge(ulong connectionId, in GuildWarGuild challenger) =>
        _offers.Enqueue(new Offer(connectionId, SystemNoticeKind.GuildWarChallenge, GuildWarAction.Accept, challenger.Name, challenger.Tag));

    /// <summary>Offers both guilds' online members the sign-up.</summary>
    public void SignUp(GuildWarMatch match)
    {
        for (int side = 0; side < 2; side++)
        {
            _online.Clear();
            roster.CollectOnline(match.Sides[side].Guild.GuildId, _online);
            for (int i = 0; i < _online.Count; i++)
            {
                _offers.Enqueue(new Offer(_online[i].ConnectionId, SystemNoticeKind.GuildWarSignUp, GuildWarAction.SignUp, match.Sides[1 - side].Guild.Name, string.Empty));
            }
        }
    }

    /// <summary>
    /// An Accept/Decline line to raise; accepting sends <paramref name="OnAccept"/>. Declining a challenge names
    /// <paramref name="ChallengerTag"/>, so an old line never withdraws the guild's own challenge.
    /// </summary>
    internal readonly record struct Offer(
        ulong ConnectionId, SystemNoticeKind Kind, GuildWarAction OnAccept, string GuildName, string ChallengerTag);
}
