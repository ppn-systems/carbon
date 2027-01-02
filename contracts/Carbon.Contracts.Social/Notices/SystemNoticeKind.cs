// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Guilds;

namespace Carbon.Contracts.Social.Notices;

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

    /// <summary>The player sent on the Guild channel but is in no guild. Args: none.</summary>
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

    /// <summary>A friend request was sent. Args: the name.</summary>
    FriendRequestSent = 16,

    /// <summary>Someone became the player's friend. Args: the name.</summary>
    FriendAdded = 17,

    /// <summary>A friend was removed. Args: the name.</summary>
    FriendRemoved = 18,

    /// <summary>A friend list is full (<see cref="SocialLimits.MaxFriends"/>). Args: the name of the player whose list is full.</summary>
    FriendListFull = 19,

    /// <summary>The two players are already friends. Args: the name.</summary>
    AlreadyFriends = 20,

    /// <summary>A request or invite was declined. Args: the name of the player who declined.</summary>
    RequestDeclined = 21,

    /// <summary>Too many friend requests or guild invites in a short time; try later. Args: none.</summary>
    TooManyRequests = 22,

    /// <summary>The player founded a guild. Args: the guild name, the tag.</summary>
    GuildCreated = 23,

    /// <summary>A guild invite was sent. Args: the name.</summary>
    GuildInviteSent = 24,

    /// <summary>Someone joined the guild (sent to every member). Args: the name.</summary>
    GuildJoined = 25,

    /// <summary>Someone left the guild (sent to every member). Args: the name.</summary>
    GuildLeft = 26,

    /// <summary>Someone was removed from the guild (sent to every member and to them). Args: the name.</summary>
    GuildKicked = 27,

    /// <summary>A member's rank changed (sent to every member). Args: the name, the new <see cref="GuildRank"/> number.</summary>
    GuildRankChanged = 28,

    /// <summary>The guild has a new leader (sent to every member). Args: the name.</summary>
    GuildLeaderChanged = 29,

    /// <summary>The guild was disbanded (sent to every member). Args: the guild name.</summary>
    GuildDisbanded = 30,

    /// <summary>A guild name or tag is not valid (length, letters or a masked word). Args: none.</summary>
    GuildNameInvalid = 31,

    /// <summary>A guild name or tag is already used. Args: none.</summary>
    GuildNameTaken = 32,

    /// <summary>The guild is full (<see cref="SocialLimits.MaxGuildMembers"/>). Args: none.</summary>
    GuildFull = 33,

    /// <summary>The player's rank does not allow that guild action. Args: none.</summary>
    GuildPermissionDenied = 34,

    /// <summary>A player is already in a guild. Args: the name.</summary>
    AlreadyInGuild = 35,

    /// <summary>The player or the target is not in the player's guild. Args: none.</summary>
    NotInGuild = 36,

    /// <summary>The player cannot pay a gold cost (founding a guild). Args: the cost.</summary>
    InsufficientGold = 37,

    /// <summary>The guild notice (MOTD) was updated (sent to every online member). Args: editor name.</summary>
    GuildNoticeUpdated = 38,

    /// <summary>The guild notice exceeds the maximum length or contains invalid characters. Args: none.</summary>
    GuildNoticeInvalid = 39,

    /// <summary>The player submitted a join application to a guild. Args: guild name.</summary>
    GuildApplicationSent = 40,

    /// <summary>The player cancelled a pending join application. Args: guild name.</summary>
    GuildApplicationCancelled = 41,

    /// <summary>An applicant submitted a guild join request (sent to online officers and leader). Args: applicant name.</summary>
    GuildApplicationReceived = 42,

    /// <summary>The guild approved the player's join application. Args: guild name.</summary>
    GuildApplicationAccepted = 43,

    /// <summary>The guild declined the player's join application. Args: guild name.</summary>
    GuildApplicationDeclined = 44,

    /// <summary>The player already has a pending application for that guild. Args: guild name.</summary>
    GuildApplicationExists = 45,

    /// <summary>The player or the target guild reached the maximum pending applications limit. Args: limit.</summary>
    GuildApplicationLimitReached = 46,

    /// <summary>The join application was withdrawn or no longer exists. Args: none.</summary>
    GuildApplicationNotFound = 47,

    /// <summary>A daily bounty contract was accepted. Args: slot index, target id.</summary>
    BountyAccepted = 48,

    /// <summary>A daily bounty contract's objective is complete and ready to claim. Args: slot index, target id.</summary>
    BountyReadyToClaim = 49,

    /// <summary>A daily bounty contract reward was claimed. Args: gold, Diamonds, tickets, and the minutes taken off a skill in
    /// training or <c>done</c> when it ended.</summary>
    BountyClaimed = 50,

    /// <summary>Someone challenges the player to a duel; answer with Accept/Decline. Args: the challenger's name.</summary>
    DuelInvite = 51,

    /// <summary>The guild cannot be disbanded or emptied while its vault holds items (ADR-085 D7). Args: none.</summary>
    GuildVaultNotEmpty = 52,

    /// <summary>The wandering trader reached a village near the player (ADR-089). Args: village tile X, tile Y.</summary>
    WanderingTraderArrived = 53,

    /// <summary>The wandering trader leaves a village near the player in five minutes (ADR-089). Args: village tile X, tile Y.</summary>
    WanderingTraderLeaving = 54,

    /// <summary>Another guild challenges the receiver's guild to a war; answer with Accept/Decline. Args: guild name.</summary>
    GuildWarChallenge = 71,

    /// <summary>A guild war was accepted; Accept signs the receiver up. Args: the other guild's name.</summary>
    GuildWarSignUp = 72,

    /// <summary>A rough gem was cut into a gem (ADR-099). Args: the gem item id.</summary>
    GemCut = 76,

    /// <summary>An offer to join a party (ADR-101). Args: inviter name.</summary>
    PartyInvite = 77,

    /// <summary>A member joined the party. Args: name.</summary>
    PartyJoined = 78,

    /// <summary>A member left the party or lost the held seat. Args: name.</summary>
    PartyLeft = 79,

    /// <summary>A member was removed by the leader. Args: name.</summary>
    PartyKicked = 80,

    /// <summary>The party ended. Args: none.</summary>
    PartyDisbanded = 81,

    /// <summary>The party has a new leader. Args: name.</summary>
    PartyLeaderChanged = 82,

    /// <summary>The invited player declined. Args: name.</summary>
    PartyDeclined = 83,

    /// <summary>A party request was refused (not leader, full, already in a party, blocked). Args: name, may be empty.</summary>
    PartyRefused = 84,

    /// <summary>A world boss will appear (ADR-102). Args: monster id, tile X, tile Y, minutes until then.</summary>
    WorldBossAnnounced = 85,

    /// <summary>The world boss was defeated. Args: monster id.</summary>
    WorldBossDefeated = 86,

    /// <summary>The world boss left unbeaten. Args: monster id.</summary>
    WorldBossEscaped = 87,

    /// <summary>The character already has every farm plot it may (ADR-103 D1). Args: the limit.</summary>
    FarmPlotLimit = 88,

    /// <summary>A farm plot only goes on farm soil in the Overworld (ADR-103 D1). Args: none.</summary>
    FarmGroundUnsuitable = 89,

    /// <summary>A hit threw the player off their mount (ADR-105 D4). Args: none.</summary>
    Unsaddled = 93,

    /// <summary>The party leader opened a rift (ADR-106). Args: leader name.</summary>
    RiftOffered = 94,

    /// <summary>A rift offer ended without a run. Args: none.</summary>
    RiftCancelled = 95,

    /// <summary>The daily rift rewards are all taken, so this clear paid nothing. Args: none.</summary>
    RiftRewardSpent = 96,

    /// <summary>Every rift zone is in use. Args: none.</summary>
    RiftFull = 97,

    /// <summary>A quest of the chain was turned in (ADR-107). Args: the quest id.</summary>
    QuestCompleted = 98,

    /// <summary>The goal of the accepted quest is met. Args: the quest id.</summary>
    QuestReady = 99,

    /// <summary>The player earned an achievement (ADR-108). Args: the achievement id.</summary>
    AchievementEarned = 100,

    /// <summary>A guild member earned a rare achievement (ADR-108 D5). Args: the member's name, the achievement id.</summary>
    GuildAchievement = 101,

    /// <summary>A seasonal event is running (ADR-109 D4). Args: the season's code (for example <c>christmas</c>).</summary>
    SeasonRunning = 102,

    /// <summary>The seasonal event ended (ADR-109). Args: the season's code.</summary>
    SeasonEnded = 103,

    /// <summary>The character already has as many sprinklers as allowed (ADR-125). Args: the limit.</summary>
    SprinklerLimit = 104,

    /// <summary>An emptied crypt chest nearby holds loot again (ADR-126 D5). Args: none.</summary>
    CryptChestRefilled = 105,

    /// <summary>A player was reported; sent to those who may mute. Args: the reporter, the reported player, the reason.</summary>
    PlayerReported = 106,

    /// <summary>
    /// A reward's money does not fit in the wallet (ADR-120): what the player asked for is refused, what comes by itself
    /// waits. Args: the currency (<c>gold</c> or <c>diamond</c>), the amount that needs room.
    /// </summary>
    WalletFull = 107,

    /// <summary>
    /// The hero was entered from another connection (ADR-138); this one is closed after the notice. Args: none.
    /// </summary>
    EnteredElsewhere = 108,

    /// <summary>The guild vault could not be checked, so the guild stays as it is. Args: none.</summary>
    GuildStoreFailed = 109,

    /// <summary>The bed the player lay down in is their home from now on (ADR-139). Args: none.</summary>
    HomeSet = 110,

    /// <summary>A friend list could not be read yet, so nothing changed. Args: none.</summary>
    FriendsUnavailable = 111,

    /// <summary>The player's horn sounded and a place for the boss is looked for (ADR-201). Args: none.</summary>
    WorldBossHornSounded = 112,

    /// <summary>A horn for a world boss is blown only in the open overworld, away from villages. Args: none.</summary>
    WorldBossHornNotHere = 113,

    /// <summary>A boss is already coming or there, so the horn stays in the bag. Args: none.</summary>
    WorldBossHornBusy = 114,

    /// <summary>A scheduled boss is close, so the horn stays in the bag. Args: minutes until it appears.</summary>
    WorldBossHornSoon = 115,

    /// <summary>No open ground was found for the boss, so the horn stays in the bag. Args: none.</summary>
    WorldBossHornNoGround = 116,

    /// <summary>The bag was locked when the boss was about to be announced, so the horn stays. Args: none.</summary>
    WorldBossHornBagBusy = 117,

    /// <summary>The boss a horn called does not come: its player has left or no longer holds a horn.</summary>
    WorldBossHornGone = 118,

    /// <summary>An outpost nearby fell with its banner (ADR-205 D6). Args: the outpost kind (<c>gnoll_camp</c>, ...).</summary>
    OutpostFreed = 119,

    /// <summary>A blow on a war banner while its master lives did nothing (ADR-205 D5). Args: none.</summary>
    BannerStillHeld = 120,

    /// <summary>
    /// The owner of a local world shut it or left it (ADR-203 D7); this connection is closed after the notice. Args: none.
    /// </summary>
    HostClosedWorld = 121,

    /// <summary>
    /// The owner of a local world sent this player out (ADR-203 D7); this connection is closed after the notice. Args: none.
    /// </summary>
    SentOutByHost = 122,
}
