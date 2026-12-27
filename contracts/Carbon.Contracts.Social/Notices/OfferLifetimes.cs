// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Notices.S2C;

namespace Carbon.Contracts.Social.Notices;

/// <summary>
/// How long each Accept/Decline offer stays answerable. The server refuses a later answer; the client closes the offer
/// at the same age, because a <see cref="SystemNoticeEvent"/> carries no lifetime.
/// </summary>
public static class OfferLifetimes
{
    /// <summary>Friend, guild and party invitations (ADR-060, ADR-101).</summary>
    public const int InvitationSeconds = 60;

    /// <summary>A trade request (ADR-059).</summary>
    public const int TradeSeconds = 20;

    /// <summary>A duel challenge (ADR-084).</summary>
    public const int DuelSeconds = 20;

    /// <summary>A guild war challenge, and the sign-up that follows it (ADR-097).</summary>
    public const int GuildWarSeconds = 300;

    /// <summary>Gets the lifetime of an offer of <paramref name="kind"/>, or 0 when the client does not know it.</summary>
    public static int SecondsOf(SystemNoticeKind kind)
    {
        if (kind is SystemNoticeKind.FriendInvite or SystemNoticeKind.GuildInvite or SystemNoticeKind.PartyInvite)
        {
            return InvitationSeconds;
        }

        if (kind is SystemNoticeKind.GuildWarChallenge or SystemNoticeKind.GuildWarSignUp)
        {
            return GuildWarSeconds;
        }

        return kind == SystemNoticeKind.TradeInvite ? TradeSeconds : kind == SystemNoticeKind.DuelInvite ? DuelSeconds : 0;
    }
}
