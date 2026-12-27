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

    // 0x7060 was FriendCommand; retired (ADR-191 D8).

    /// <summary>Asks an online player to be friends (ADR-060).</summary>
    public const ushort RequestFriend = 0x7062;

    /// <summary>Removes a friend from both lists (ADR-060).</summary>
    public const ushort RemoveFriend = 0x7064;

    /// <summary>The player's friend list with online flags (ADR-060).</summary>
    public const ushort FriendListChangedEvent = 0x7860;

    /// <summary>One friend came online or went offline (ADR-060).</summary>
    public const ushort FriendPresenceChangedEvent = 0x7861;

    // ── Parties ─────────────────────────────────────────────────────────────────
    // Parties.

    // 0x7080 was PartyCommand; retired (ADR-191 D8).

    /// <summary>Invites a player by name (ADR-101).</summary>
    public const ushort InviteToParty = 0x7084;

    /// <summary>Leaves the party (ADR-101).</summary>
    public const ushort LeaveParty = 0x7086;

    /// <summary>Removes a member; leader only (ADR-101).</summary>
    public const ushort KickPartyMember = 0x7088;

    /// <summary>Hands the lead to a member; leader only (ADR-101).</summary>
    public const ushort PromotePartyMember = 0x708A;

    /// <summary>Ends the party; leader only (ADR-101).</summary>
    public const ushort DisbandParty = 0x708C;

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

    // 0x70A0 was GuildCommand; retired (ADR-191 D8).

    /// <summary>Founds a guild, which costs gold; the founder leads it (ADR-060).</summary>
    public const ushort FoundGuild = 0x70A4;

    /// <summary>Invites an online player, who answers on a system line; leader and officers (ADR-060).</summary>
    public const ushort InviteToGuild = 0x70A6;

    /// <summary>Leaves the guild; a leader hands the lead over first unless they are the last member (ADR-060).</summary>
    public const ushort LeaveGuild = 0x70A8;

    /// <summary>Removes a member of a lower rank (ADR-060).</summary>
    public const ushort KickGuildMember = 0x70AA;

    /// <summary>Makes a member an officer; leader only (ADR-060).</summary>
    public const ushort PromoteGuildMember = 0x70AC;

    /// <summary>Makes an officer a member; leader only (ADR-060).</summary>
    public const ushort DemoteGuildMember = 0x70AE;

    /// <summary>Hands the lead to another member, and the old leader becomes an officer; leader only (ADR-060).</summary>
    public const ushort HandOverGuildLead = 0x70B0;

    /// <summary>Closes the guild and removes every member; leader only (ADR-060).</summary>
    public const ushort DisbandGuild = 0x70B2;

    /// <summary>Changes the guild notice; leader and officers (ADR-066).</summary>
    public const ushort SetGuildNotice = 0x70B4;

    /// <summary>Asks to join a guild (ADR-066).</summary>
    public const ushort ApplyToGuild = 0x70B6;

    /// <summary>Withdraws a pending application (ADR-066).</summary>
    public const ushort CancelGuildApplication = 0x70B8;

    /// <summary>Takes a pending applicant into the guild; leader and officers (ADR-066).</summary>
    public const ushort AcceptGuildApplication = 0x70BA;

    /// <summary>Turns a pending applicant down; leader and officers (ADR-066).</summary>
    public const ushort DeclineGuildApplication = 0x70BC;

    /// <summary>The player queries the guild directory and leaderboard (ADR-066).</summary>
    public const ushort ListGuilds = 0x70A2;

    /// <summary>The player's guild and member list (ADR-060).</summary>
    public const ushort GuildChangedEvent = 0x78A0;

    /// <summary>Guild tags drawn before player names (ADR-060).</summary>
    public const ushort GuildTagsChangedEvent = 0x78A1;

    /// <summary>One page of the ranked guild directory and the player's pending applications (ADR-066).</summary>
    public const ushort ListGuildsReply = 0x78A2;

    /// <summary>Pending guild join applications visible to officers and the leader (ADR-066).</summary>
    public const ushort GuildApplicationsChangedEvent = 0x78A3;

    // ── GuildVault ──────────────────────────────────────────────────────────────
    // The vault of a guild.

    // 0x70E0 was GuildVaultCommand; retired (ADR-191 D8).

    /// <summary>Opens the vault at the guild chest (ADR-085).</summary>
    public const ushort OpenGuildVault = 0x70E2;

    /// <summary>Moves a bag stack into the vault (ADR-085).</summary>
    public const ushort DepositInGuildVault = 0x70E4;

    /// <summary>Moves a vault stack into the bag (ADR-085).</summary>
    public const ushort WithdrawFromGuildVault = 0x70E6;

    /// <summary>Gives gold to the guild, which is destroyed and counts toward the next level (ADR-085).</summary>
    public const ushort DonateToGuild = 0x70E8;

    /// <summary>The guild's level, progress and vault contents (ADR-085).</summary>
    public const ushort GuildVaultChangedEvent = 0x78E0;

    /// <summary>The newest lines of the guild vault log (ADR-085).</summary>
    public const ushort GuildVaultLogChangedEvent = 0x78E1;

    // ── GuildWars ───────────────────────────────────────────────────────────────
    // Wars between two guilds.

    // 0x7100 was GuildWarCommand; retired (ADR-191 D8).

    /// <summary>Challenges another guild to a war; leader and officers (ADR-097).</summary>
    public const ushort ChallengeGuild = 0x7102;

    /// <summary>Accepts the challenge on the own guild; leader and officers (ADR-097).</summary>
    public const ushort AcceptGuildWar = 0x7104;

    /// <summary>Declines another guild's challenge, or withdraws the own one; leader and officers (ADR-097).</summary>
    public const ushort DeclineGuildWar = 0x7106;

    /// <summary>Puts the sender on the list of fighters (ADR-097).</summary>
    public const ushort SignUpForGuildWar = 0x7108;

    /// <summary>Takes the sender off the list, or out of the war (ADR-097).</summary>
    public const ushort LeaveGuildWar = 0x710A;

    /// <summary>The receiver's view of its guild war (ADR-097).</summary>
    public const ushort GuildWarChangedEvent = 0x7900;
}
