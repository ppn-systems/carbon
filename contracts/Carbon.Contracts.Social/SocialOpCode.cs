// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social;

/// <summary>
/// Opcodes of the social module, band <c>0x7000-0x7FFF</c> (ADR-191 D2): a request is even, the packet that answers only it is the
/// request + 1, and everything else the server sends starts at the band + <c>0x800</c>.
/// </summary>
public static class SocialOpCode
{
    // ── Chat ────────────────────────────────────────────────────────────────────
    // Chat lines, its settings and who is blocked.

    /// <summary>The player sends one chat line on a channel.</summary>
    public const ushort SendChatLine = 0x7000;

    /// <summary>The player blocks or unblocks another player by name.</summary>
    public const ushort SetPlayerBlocked = 0x7002;

    /// <summary>One chat line delivered to a recipient.</summary>
    public const ushort ChatMessageEvent = 0x7800;

    /// <summary>Chat settings the client shows before sending (the World line's diamond fee).</summary>
    public const ushort ChatSettingsChangedEvent = 0x7801;

    /// <summary>The player's persisted chat block list synced from the server (ADR-066).</summary>
    public const ushort BlockedListChangedEvent = 0x7802;

    // ── Commands ────────────────────────────────────────────────────────────────
    // Slash commands.

    /// <summary>The player runs a server-authoritative slash command (ADR-065).</summary>
    public const ushort RunCommandLine = 0x7020;

    /// <summary>Authorized command specifications synced to the client for autocomplete and help (ADR-065).</summary>
    public const ushort CommandTreeChangedEvent = 0x7820;

    /// <summary>Language-neutral command execution result or error notice (ADR-065).</summary>
    public const ushort CommandFeedbackEvent = 0x7821;

    // ── Notices ─────────────────────────────────────────────────────────────────
    // Notices the server shows and their answers.

    /// <summary>The player accepts or declines a system notice that offers a choice (trade, friend or guild invite).</summary>
    public const ushort AnswerSystemNotice = 0x7040;

    /// <summary>One system line, localized on the client from its kind and arguments.</summary>
    public const ushort SystemNoticeEvent = 0x7840;

    // ── Friends ─────────────────────────────────────────────────────────────────
    // The friend list.

    /// <summary>The player asks someone to be friends or removes a friend (ADR-060).</summary>
    public const ushort FriendCommand = 0x7060;

    /// <summary>The player's friend list with online flags (ADR-060).</summary>
    public const ushort FriendListChangedEvent = 0x7860;

    /// <summary>One friend came online or went offline (ADR-060).</summary>
    public const ushort FriendPresenceChangedEvent = 0x7861;

    // ── Parties ─────────────────────────────────────────────────────────────────
    // Parties.

    /// <summary>Invite, leave, remove, promote or disband a party (ADR-101).</summary>
    public const ushort PartyCommand = 0x7080;

    /// <summary>The player pings a tile for their party (ADR-122).</summary>
    public const ushort PingParty = 0x7082;

    /// <summary>The receiver's party roster (ADR-101).</summary>
    public const ushort PartyChangedEvent = 0x7880;

    /// <summary>One party member's condition (ADR-101).</summary>
    public const ushort PartyVitalsChangedEvent = 0x7881;

    /// <summary>A party member's ping (ADR-122).</summary>
    public const ushort PartyPingedEvent = 0x7882;

    // ── Guilds ──────────────────────────────────────────────────────────────────
    // Guilds, their directory and applications.

    /// <summary>The player creates, joins, manages or leaves a guild (ADR-060).</summary>
    public const ushort GuildCommand = 0x70A0;

    /// <summary>The player queries the guild directory and leaderboard (ADR-066).</summary>
    public const ushort ListGuilds = 0x70A2;

    /// <summary>The player's guild and member list (ADR-060).</summary>
    public const ushort GuildChangedEvent = 0x78A0;

    /// <summary>Guild tags drawn before player names (ADR-060).</summary>
    public const ushort GuildTagsChangedEvent = 0x78A1;

    /// <summary>One page of the ranked guild directory and the player's pending applications (ADR-066).</summary>
    public const ushort GuildDirectoryChangedEvent = 0x78A2;

    /// <summary>Pending guild join applications visible to officers and the leader (ADR-066).</summary>
    public const ushort GuildApplicationsChangedEvent = 0x78A3;

    // ── GuildVault ──────────────────────────────────────────────────────────────
    // The vault of a guild.

    /// <summary>The player opens the guild vault, deposits, withdraws or donates gold (ADR-085).</summary>
    public const ushort GuildVaultCommand = 0x70E0;

    /// <summary>The guild's level, progress and vault contents (ADR-085).</summary>
    public const ushort GuildVaultChangedEvent = 0x78E0;

    /// <summary>The newest lines of the guild vault log (ADR-085).</summary>
    public const ushort GuildVaultLogChangedEvent = 0x78E1;

    // ── GuildWars ───────────────────────────────────────────────────────────────
    // Wars between two guilds.

    /// <summary>Challenge, answer, sign up for or leave a guild war (ADR-097).</summary>
    public const ushort GuildWarCommand = 0x7100;

    /// <summary>The receiver's view of its guild war (ADR-097).</summary>
    public const ushort GuildWarChangedEvent = 0x7900;
}
