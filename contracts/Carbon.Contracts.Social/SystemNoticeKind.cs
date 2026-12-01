// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social;

/// <summary>
/// What a system line says (ADR-058). The server sends only the kind and its arguments; the client picks the localized
/// text (<c>chat.notice.&lt;kind&gt;</c>), so the server never sends player-facing sentences. Append only.
/// </summary>
public enum SystemNoticeKind : byte
{
    /// <summary>No notice.</summary>
    None = 0,

    /// <summary>The player reached a level. Args: the new level.</summary>
    LevelUp = 1,

    /// <summary>A boss appeared near the player. Args: the monster id (<c>monsters.json</c>).</summary>
    BossSpawned = 2,

    /// <summary>A server announcement written by the operator. Args: the announcement text.</summary>
    Announcement = 3,

    /// <summary>A whisper or block target is not online or does not exist. Args: the name.</summary>
    PlayerNotFound = 4,

    /// <summary>The player is muted for sending too fast. Args: seconds left.</summary>
    Muted = 5,

    /// <summary>A line was dropped because the player sent too fast on that channel. Args: none.</summary>
    RateLimited = 6,

    /// <summary>The player blocked someone. Args: the name.</summary>
    Blocked = 7,

    /// <summary>The player unblocked someone. Args: the name.</summary>
    Unblocked = 8,

    /// <summary>The guild channel is not available yet. Args: none.</summary>
    GuildUnavailable = 9,

    /// <summary>Someone offers a trade; answer with Accept/Decline. Args: the offering player's name.</summary>
    TradeInvite = 10,

    /// <summary>Someone asks to be friends; answer with Accept/Decline. Args: the asking player's name.</summary>
    FriendInvite = 11,

    /// <summary>Someone invites the player to a guild; answer with Accept/Decline. Args: the inviter, the guild name.</summary>
    GuildInvite = 12,

    /// <summary>A line was empty or not valid text after cleaning. Args: none.</summary>
    MessageRejected = 13,

    /// <summary>An offer expired or was already answered. Args: none.</summary>
    OfferExpired = 14,

    /// <summary>A World line was not sent: the player cannot pay its diamond fee. Args: the fee. Shown as a visual cue, not a sentence.</summary>
    InsufficientDiamonds = 15,
}
