// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social;

/// <summary>
/// Carbon social opcodes: chat and system notices (ADR-058), friends and guilds (ADR-060).
/// <para>Range <c>0x5000–0x50FF</c> (Social band) is reserved for the Social module.</para>
/// </summary>
/// <remarks>
/// Opcode layout within the Social range:
/// <list type="table">
///   <item><term>0x5001–0x500F</term><description>C2S — chat send, block list, notice answers, friend and guild commands</description></item>
///   <item><term>0x5010–0x501F, 0x5020–0x502F</term><description>S2C — chat lines, system notices, friend list, guild info and tags, party; 0x5022–0x5023 achievements and titles</description></item>
/// </list>
/// </remarks>
public static class SocialOpCode
{
    // ── C2S: Client → Server (0x5001–0x500F) ────────────────────────────────

    /// <summary>The player sends one chat line on a channel.</summary>
    public const ushort ChatSend = 0x5001;

    /// <summary>The player blocks or unblocks another player by name.</summary>
    public const ushort ChatBlock = 0x5002;

    /// <summary>The player accepts or declines a system notice that offers a choice (trade, friend or guild invite).</summary>
    public const ushort SystemNoticeAnswer = 0x5003;

    /// <summary>The player asks someone to be friends or removes a friend (ADR-060).</summary>
    public const ushort FriendCommand = 0x5004;

    /// <summary>The player creates, joins, manages or leaves a guild (ADR-060).</summary>
    public const ushort GuildCommand = 0x5005;

    /// <summary>The player runs a server-authoritative slash command (ADR-065).</summary>
    public const ushort CommandExecute = 0x5006;

    /// <summary>The player queries the guild directory and leaderboard (ADR-066).</summary>
    public const ushort GuildDirectoryRequest = 0x5007;

    /// <summary>The player opens the guild vault, deposits, withdraws or donates gold (ADR-085).</summary>
    public const ushort GuildVaultCommand = 0x5008;

    /// <summary>Challenge, answer, sign up for or leave a guild war (ADR-097).</summary>
    public const ushort GuildWarCommand = 0x5009;

    /// <summary>Invite, leave, remove, promote or disband a party (ADR-101).</summary>
    public const ushort PartyCommand = 0x500A;

    /// <summary>Ask for achievement progress or choose the shown title (ADR-108).</summary>
    public const ushort AchievementCommand = 0x500B;

    /// <summary>The player pings a tile for their party (ADR-122).</summary>
    public const ushort PartyPing = 0x500C;

    // ── S2C: Server → Client (0x5010–0x501F) ────────────────────────────────

    /// <summary>One chat line delivered to a recipient.</summary>
    public const ushort ChatMessage = 0x5010;

    /// <summary>One system line, localized on the client from its kind and arguments.</summary>
    public const ushort SystemNotice = 0x5011;

    /// <summary>Chat settings the client shows before sending (the World line's diamond fee).</summary>
    public const ushort ChatSettings = 0x5012;

    /// <summary>The player's friend list with online flags (ADR-060).</summary>
    public const ushort FriendList = 0x5013;

    /// <summary>One friend came online or went offline (ADR-060).</summary>
    public const ushort FriendPresence = 0x5014;

    /// <summary>The player's guild and member list (ADR-060).</summary>
    public const ushort GuildInfo = 0x5015;

    /// <summary>Guild tags drawn before player names (ADR-060).</summary>
    public const ushort GuildTagSync = 0x5016;

    /// <summary>Authorized command specifications synced to the client for autocomplete and help (ADR-065).</summary>
    public const ushort CommandTreeSync = 0x5017;

    /// <summary>Language-neutral command execution result or error notice (ADR-065).</summary>
    public const ushort CommandFeedback = 0x5018;

    /// <summary>The player's persisted chat block list synced from the server (ADR-066).</summary>
    public const ushort BlockedList = 0x5019;

    /// <summary>One page of the ranked guild directory and the player's pending applications (ADR-066).</summary>
    public const ushort GuildDirectorySync = 0x501A;

    /// <summary>Pending guild join applications visible to officers and the leader (ADR-066).</summary>
    public const ushort GuildApplicationsSync = 0x501B;

    /// <summary>The guild's level, progress and vault contents (ADR-085).</summary>
    public const ushort GuildVaultStatus = 0x501C;

    /// <summary>The newest lines of the guild vault log (ADR-085).</summary>
    public const ushort GuildVaultLog = 0x501D;

    /// <summary>The receiver's view of its guild war (ADR-097).</summary>
    public const ushort GuildWarStatus = 0x501E;

    /// <summary>The receiver's party roster (ADR-101).</summary>
    public const ushort PartyStatus = 0x5020;

    /// <summary>One party member's condition (ADR-101).</summary>
    public const ushort PartyVitals = 0x5021;

    /// <summary>The receiver's achievement progress (ADR-108).</summary>
    public const ushort AchievementStatus = 0x5022;

    /// <summary>Titles shown beside player names (ADR-108).</summary>
    public const ushort PlayerTitleSync = 0x5023;

    /// <summary>A party member's ping (ADR-122).</summary>
    public const ushort PartyPingShown = 0x5024;
}
