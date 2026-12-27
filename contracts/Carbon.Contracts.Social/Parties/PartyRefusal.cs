// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Notices;

namespace Carbon.Contracts.Social.Parties;

/// <summary>
/// Why a party request was refused: the second argument of a <see cref="SystemNoticeKind.PartyRefused"/> notice, after
/// the player's name. A notice without it means the sender is in no party.
/// </summary>
public static class PartyRefusal
{
    /// <summary>The other player cannot be partied with: blocked either way, or in a party. One reason for both (ADR-060 D3).</summary>
    public const string Unavailable = "unavailable";

    /// <summary>The party has no free seat.</summary>
    public const string Full = "full";

    /// <summary>Only the leader may do that.</summary>
    public const string NotLeader = "not_leader";

    /// <summary>The sender is in no party.</summary>
    public const string NoParty = "no_party";

    /// <summary>The named player is not in the party.</summary>
    public const string NotMember = "not_member";

    /// <summary>The request named the sender.</summary>
    public const string Self = "self";
}
