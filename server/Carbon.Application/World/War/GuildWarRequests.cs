// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Social.Guilds;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.World.Players;
using Carbon.Application.World.War.Arena;
using Carbon.Application.World.War.Diplomacy;
using Carbon.Application.World.War.Matches;
using Carbon.Combat.War;
using Carbon.Contracts.Social.GuildWars;

namespace Carbon.Application.World.War;

/// <summary>
/// Takes a player's request about a war: finds who asks and hands it to whoever does it. Only used under the war world's
/// lock.
/// </summary>
/// <param name="players">The players standing in this world.</param>
/// <param name="roster">The guild of who asks.</param>
/// <param name="matches">The wars of this world.</param>
/// <param name="diplomacy">The challenge.</param>
/// <param name="signUps">The list.</param>
/// <param name="wayHome">Walking off the field.</param>
/// <param name="doors">A stopping server declares and joins no war.</param>
internal sealed class GuildWarRequests(
    PlayerRegistry players, IGuildWarRoster roster, GuildWarMatches matches, GuildWarDiplomacy diplomacy, GuildWarSignUps signUps,
    GuildWarWayHome wayHome, ShutdownDoors doors)
{
    /// <summary>Applies one request.</summary>
    /// <returns><see cref="GuildWarResult.None"/> when taken, else why not.</returns>
    public GuildWarResult ApplyLocked(ulong connectionId, GuildWarAction action, string targetTag, bool unfit)
    {
        // Leaving works for a fighter who is already out of the guild.
        if (action == GuildWarAction.Leave && players.TryGetByConnection(connectionId, out PlayerState? here) && here.Bout is WarFighter mine)
        {
            wayHome.LeaveLocked(mine);
            return GuildWarResult.None;
        }

        if (!roster.TryGetMember(connectionId, out GuildWarMember member))
        {
            return GuildWarResult.NoGuild;
        }

        GuildWarMatch? match = matches.OpenOf(member.GuildId);
        int side = match?.War.SideOf(member.GuildId) ?? -1;
        (GuildWarStep step, GuildWarResult refusal) = GuildWarRequestRules.Judge(
            action, member.Rank, doors.IsClosed, match?.War.Phase ?? GuildWarPhase.None, side, targetTag.Length > 0, unfit);
        return step switch
        {
            GuildWarStep.Challenge => diplomacy.Challenge(member, targetTag),
            GuildWarStep.Accept => diplomacy.Accept(connectionId, match!),
            GuildWarStep.Decline => diplomacy.Decline(match!),
            GuildWarStep.Withdraw => diplomacy.Withdraw(match!),
            GuildWarStep.SignUp => signUps.SignUp(match!, side, member),
            GuildWarStep.SignOff => signUps.SignOff(match!, side, member),
            GuildWarStep.None => refusal,
            _ => refusal,
        };
    }
}
