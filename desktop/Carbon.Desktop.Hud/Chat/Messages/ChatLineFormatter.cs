// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Commands;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Parties;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Hud.Activities.Festivals;
using Carbon.Desktop.Hud.Chat.Autocomplete;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.ItemCells;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Landmarks.Outposts;

namespace Carbon.Desktop.Hud.Chat.Messages;

/// <summary>
/// Turns a <see cref="ChatLine"/> into the text the panel draws (ADR-058): player lines as <c>name: text</c> (whispers
/// with From/To), system lines localized from <c>chat.notice.*</c>, plus the channel colours.
/// </summary>
internal static class ChatLineFormatter
{
    /// <summary>World channel colour.</summary>
    internal static readonly ColorRgba WorldColor = new(238, 214, 150, 255);

    /// <summary>Nearby channel colour.</summary>
    internal static readonly ColorRgba NearbyColor = new(236, 240, 245, 255);

    /// <summary>Whisper colour.</summary>
    internal static readonly ColorRgba WhisperColor = new(226, 156, 236, 255);

    /// <summary>Party colour.</summary>
    internal static readonly ColorRgba PartyColor = new(56, 220, 210, 255);

    /// <summary>Guild colour.</summary>
    internal static readonly ColorRgba GuildColor = new(124, 216, 146, 255);

    /// <summary>System colour.</summary>
    internal static readonly ColorRgba SystemColor = new(255, 196, 96, 255);

    /// <summary>Clickable name colour.</summary>
    internal static readonly ColorRgba NameColor = new(140, 200, 255, 255);

    /// <summary>Command error colour.</summary>
    internal static readonly ColorRgba ErrorColor = new(248, 128, 128, 255);

    /// <summary>Gets the colour of a chat line (command errors use red; otherwise its channel colour).</summary>
    /// <param name="line">The line.</param>
    /// <returns>The colour.</returns>
    internal static ColorRgba ColorOf(ChatLine line) => line.IsCommandError ? ErrorColor : ColorOf(line.Channel);

    /// <summary>Gets the colour of a channel.</summary>
    /// <param name="channel">The channel.</param>
    /// <returns>The colour.</returns>
    internal static ColorRgba ColorOf(ChatChannel channel) => channel switch
    {
        ChatChannel.World => WorldColor,
        ChatChannel.Whisper => WhisperColor,
        ChatChannel.Guild => GuildColor,
        ChatChannel.Party => PartyColor,
        ChatChannel.System => SystemColor,
        ChatChannel.None => NearbyColor,
        ChatChannel.Nearby => NearbyColor,
        _ => NearbyColor,
    };

    /// <summary>Formats <paramref name="line"/> and finds the clickable sender name in it.</summary>
    /// <param name="line">The line.</param>
    /// <param name="nameStart">Index of the sender name, or -1.</param>
    /// <param name="nameLength">Length of the sender name.</param>
    /// <param name="villages">The villages the hero knows, to name one a notice speaks of.</param>
    /// <returns>The display text.</returns>
    internal static string Format(ChatLine line, out int nameStart, out int nameLength, KnownVillages? villages = null)
    {
        ArgumentNullException.ThrowIfNull(line);
        nameStart = -1;
        nameLength = 0;
        if (line.Channel == ChatChannel.System)
        {
            return FormatNotice(line, villages);
        }

        string key = line.Channel != ChatChannel.Whisper ? "chat.line.say" : line.IsOutgoing ? "chat.line.whisper_to" : "chat.line.whisper_from";
        string text = GameText.Format(key, new TextArg("name", line.SenderName), new TextArg("text", line.Text));
        if (line.SenderName.Length > 0)
        {
            nameStart = text.IndexOf(line.SenderName, StringComparison.Ordinal);
            nameLength = nameStart >= 0 ? line.SenderName.Length : 0;
        }

        return text;
    }

    // An id this client does not know shows as it came.
    private static string OutpostName(string id) => !OutpostKinds.TryParse(id, out OutpostKind kind) ? id : kind switch
    {
        OutpostKind.GnollCamp => GameText.Get("outpost.gnoll_camp.name"),
        OutpostKind.BrokenWatchtower => GameText.Get("outpost.broken_watchtower.name"),
        OutpostKind.AshenAltar => GameText.Get("outpost.ashen_altar.name"),
        _ => id,
    };

    /// <summary>Localizes a system line.</summary>
    /// <param name="line">The line.</param>
    /// <param name="villages">The villages the hero knows.</param>
    /// <returns>The display text.</returns>
    internal static string FormatNotice(ChatLine line, KnownVillages? villages = null)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (line.CommandFeedbackCode != CommandFeedbackCode.None)
        {
            return CommandFeedbackFormatter.Format(line.CommandFeedbackCode, line.Args);
        }

        string a0 = line.Args.Length > 0 ? line.Args[0] : string.Empty;
        string a1 = line.Args.Length > 1 ? line.Args[1] : string.Empty;
        string a2 = line.Args.Length > 2 ? line.Args[2] : string.Empty;
        string a3 = line.Args.Length > 3 ? line.Args[3] : string.Empty;
        return line.NoticeKind switch
        {
            SystemNoticeKind.LevelUp => GameText.Format("chat.notice.realm_breakthrough", new TextArg("realm", GameText.PowerRealmName(a0))),
            SystemNoticeKind.BossSpawned => GameText.Format("chat.notice.boss_spawned", new TextArg("monster", GameText.MonsterName(a0, a0))),
            SystemNoticeKind.WorldBossAnnounced => GameText.Format(a3 == "1" ? "chat.notice.world_boss_announced.one" : "chat.notice.world_boss_announced.other", new TextArg("monster", GameText.MonsterName(a0, a0)), new TextArg("x", a1), new TextArg("y", a2), TextArg.Digits("minutes", a3)),
            SystemNoticeKind.WorldBossDefeated => GameText.Format("chat.notice.world_boss_defeated", new TextArg("monster", GameText.MonsterName(a0, a0))),
            SystemNoticeKind.WorldBossEscaped => GameText.Format("chat.notice.world_boss_escaped", new TextArg("monster", GameText.MonsterName(a0, a0))),
            SystemNoticeKind.WorldBossHornSounded => GameText.Get("chat.notice.boss_horn_sounded"),
            SystemNoticeKind.WorldBossHornNotHere => GameText.Get("chat.notice.boss_horn_not_here"),
            SystemNoticeKind.WorldBossHornBusy => GameText.Get("chat.notice.boss_horn_busy"),
            SystemNoticeKind.WorldBossHornSoon => GameText.Format(a0 == "1" ? "chat.notice.boss_horn_soon.one" : "chat.notice.boss_horn_soon.other", TextArg.Digits("minutes", a0)),
            SystemNoticeKind.WorldBossHornNoGround => GameText.Get("chat.notice.boss_horn_no_ground"),
            SystemNoticeKind.WorldBossHornBagBusy => GameText.Get("chat.notice.boss_horn_bag_busy"),
            SystemNoticeKind.WorldBossHornGone => GameText.Get("chat.notice.boss_horn_gone"),
            SystemNoticeKind.WanderingTraderArrived => VillageNear(villages, a0, a1) is { } reached
                ? GameText.Format("chat.notice.wandering_trader_arrived_named", new TextArg("village", reached), new TextArg("x", a0), new TextArg("y", a1))
                : GameText.Format("chat.notice.wandering_trader_arrived", new TextArg("x", a0), new TextArg("y", a1)),
            SystemNoticeKind.WanderingTraderLeaving => VillageNear(villages, a0, a1) is { } leaving
                ? GameText.Format(
                    a2 == "0" ? "chat.notice.wandering_trader_leaving_soon_named" : "chat.notice.wandering_trader_leaving_named",
                    new TextArg("village", leaving), new TextArg("x", a0), new TextArg("y", a1), TextArg.Digits("minutes", a2))
                : GameText.Format(
                    a2 == "0" ? "chat.notice.wandering_trader_leaving_soon" : "chat.notice.wandering_trader_leaving",
                    new TextArg("x", a0), new TextArg("y", a1), TextArg.Digits("minutes", a2)),
            SystemNoticeKind.SeasonRunning => GameText.Format("chat.notice.season_running", new TextArg("season", SeasonNames.Of(a0))),
            SystemNoticeKind.SeasonEnded => GameText.Format("chat.notice.season_ended", new TextArg("season", SeasonNames.Of(a0))),
            SystemNoticeKind.Announcement => GameText.Format("chat.notice.announcement", new TextArg("text", a0)),
            SystemNoticeKind.PlayerReported => GameText.Format(
                "chat.notice.player_reported", new TextArg("reporter", a0), new TextArg("player", a1), new TextArg("reason", a2)),
            SystemNoticeKind.PlayerNotFound => GameText.Format("chat.notice.player_not_found", new TextArg("name", a0)),
            SystemNoticeKind.FarmPlotLimit => GameText.Format("chat.notice.farm_plot_limit", TextArg.Digits("limit", a0)),
            SystemNoticeKind.SprinklerLimit => GameText.Format("chat.notice.sprinkler_limit", TextArg.Digits("limit", a0)),
            SystemNoticeKind.FarmGroundUnsuitable => GameText.Get("chat.notice.farm_ground_unsuitable"),
            SystemNoticeKind.Muted => GameText.Format("chat.notice.muted", TextArg.Digits("seconds", a0)),
            SystemNoticeKind.RateLimited => GameText.Get("chat.notice.rate_limited"),
            SystemNoticeKind.Blocked => GameText.Format("chat.notice.blocked", new TextArg("name", a0)),
            SystemNoticeKind.Unblocked => GameText.Format("chat.notice.unblocked", new TextArg("name", a0)),
            SystemNoticeKind.PartyInvite => GameText.Format("chat.notice.party_invite", new TextArg("name", a0)),
            SystemNoticeKind.PartyJoined => GameText.Format("chat.notice.party_joined", new TextArg("name", a0)),
            SystemNoticeKind.PartyLeft => GameText.Format("chat.notice.party_left", new TextArg("name", a0)),
            SystemNoticeKind.PartyKicked => GameText.Format("chat.notice.party_kicked", new TextArg("name", a0)),
            SystemNoticeKind.PartyLeaderChanged => GameText.Format("chat.notice.party_leader_changed", new TextArg("name", a0)),
            SystemNoticeKind.PartyDeclined => GameText.Format("chat.notice.party_declined", new TextArg("name", a0)),
            SystemNoticeKind.PartyDisbanded => GameText.Get("chat.notice.party_disbanded"),
            SystemNoticeKind.PartyRefused => GameText.Format(PartyRefusalKey(a1), new TextArg("name", a0)),
            SystemNoticeKind.RiftOffered => GameText.Format("chat.notice.rift_offered", new TextArg("name", a0)),
            SystemNoticeKind.RiftCancelled => GameText.Get("chat.notice.rift_cancelled"),
            SystemNoticeKind.RiftRewardSpent => GameText.Get("chat.notice.rift_reward_spent"),
            SystemNoticeKind.RiftFull => GameText.Get("chat.notice.rift_full"),
            SystemNoticeKind.CryptChestRefilled => GameText.Get("chat.notice.crypt_chest_refilled"),
            SystemNoticeKind.OutpostFreed => GameText.Format("chat.notice.outpost_freed", new TextArg("place", OutpostName(a0))),
            SystemNoticeKind.BannerStillHeld => GameText.Get("chat.notice.banner_still_held"),
            SystemNoticeKind.GuildUnavailable => GameText.Get("chat.notice.guild_unavailable"),
            SystemNoticeKind.TradeInvite => GameText.Format("chat.notice.trade_invite", new TextArg("name", a0)),
            SystemNoticeKind.DuelInvite => GameText.Format("chat.notice.duel_invite", new TextArg("name", a0)),
            SystemNoticeKind.GuildWarChallenge => GameText.Format("chat.notice.guild_war_challenge", new TextArg("guild", a0)),
            SystemNoticeKind.GuildWarSignUp => GameText.Format("chat.notice.guild_war_signup", new TextArg("guild", a0)),
            SystemNoticeKind.FriendInvite => GameText.Format("chat.notice.friend_invite", new TextArg("name", a0)),
            SystemNoticeKind.GuildInvite => GameText.Format("chat.notice.guild_invite", new TextArg("name", a0), new TextArg("guild", a1)),
            SystemNoticeKind.MessageRejected => GameText.Get("chat.notice.message_rejected"),
            SystemNoticeKind.OfferExpired => GameText.Get("chat.notice.offer_expired"),
            SystemNoticeKind.InsufficientDiamonds => string.Empty,
            SystemNoticeKind.FriendRequestSent => GameText.Format("chat.notice.friend_request_sent", new TextArg("name", a0)),
            SystemNoticeKind.FriendAdded => GameText.Format("chat.notice.friend_added", new TextArg("name", a0)),
            SystemNoticeKind.FriendRemoved => GameText.Format("chat.notice.friend_removed", new TextArg("name", a0)),
            SystemNoticeKind.FriendListFull => GameText.Format("chat.notice.friend_list_full", new TextArg("name", a0)),
            SystemNoticeKind.AlreadyFriends => GameText.Format("chat.notice.already_friends", new TextArg("name", a0)),
            SystemNoticeKind.FriendsUnavailable => GameText.Get("chat.notice.friends_unavailable"),
            SystemNoticeKind.RequestDeclined => GameText.Format("chat.notice.request_declined", new TextArg("name", a0)),
            SystemNoticeKind.TooManyRequests => GameText.Get("chat.notice.too_many_requests"),
            SystemNoticeKind.GuildCreated => GameText.Format("chat.notice.guild_created", new TextArg("guild", a0), new TextArg("tag", a1)),
            SystemNoticeKind.GuildInviteSent => GameText.Format("chat.notice.guild_invite_sent", new TextArg("name", a0)),
            SystemNoticeKind.GuildJoined => GameText.Format("chat.notice.guild_joined", new TextArg("name", a0)),
            SystemNoticeKind.GuildLeft => GameText.Format("chat.notice.guild_left", new TextArg("name", a0)),
            SystemNoticeKind.GuildKicked => GameText.Format("chat.notice.guild_kicked", new TextArg("name", a0)),
            SystemNoticeKind.GuildVaultNotEmpty => GameText.Get("chat.notice.guild_vault_not_empty"),
            SystemNoticeKind.GuildStoreFailed => GameText.Get("chat.notice.guild_store_failed"),
            SystemNoticeKind.GuildRankChanged => GameText.Format("chat.notice.guild_rank_changed", new TextArg("name", a0), new TextArg("rank", RankName(a1))),
            SystemNoticeKind.GuildLeaderChanged => GameText.Format("chat.notice.guild_leader_changed", new TextArg("name", a0)),
            SystemNoticeKind.GuildDisbanded => GameText.Format("chat.notice.guild_disbanded", new TextArg("guild", a0)),
            SystemNoticeKind.GuildNameInvalid => GameText.Get("chat.notice.guild_name_invalid"),
            SystemNoticeKind.GuildNameTaken => GameText.Get("chat.notice.guild_name_taken"),
            SystemNoticeKind.GuildFull => GameText.Get("chat.notice.guild_full"),
            SystemNoticeKind.GuildPermissionDenied => GameText.Get("chat.notice.guild_permission_denied"),
            SystemNoticeKind.AlreadyInGuild => GameText.Format("chat.notice.already_in_guild", new TextArg("name", a0)),
            SystemNoticeKind.NotInGuild => GameText.Get("chat.notice.not_in_guild"),
            SystemNoticeKind.InsufficientGold => GameText.Format("chat.notice.insufficient_gold", TextArg.Digits("cost", a0)),
            SystemNoticeKind.GuildNoticeUpdated => GameText.Format("chat.notice.guild_notice_updated", new TextArg("name", a0)),
            SystemNoticeKind.GuildNoticeInvalid => GameText.Get("chat.notice.guild_notice_invalid"),
            SystemNoticeKind.GuildApplicationSent => GameText.Format("chat.notice.guild_application_sent", new TextArg("guild", a0)),
            SystemNoticeKind.GuildApplicationCancelled => GameText.Format("chat.notice.guild_application_cancelled", new TextArg("guild", a0)),
            SystemNoticeKind.GuildApplicationReceived => GameText.Format("chat.notice.guild_application_received", new TextArg("name", a0)),
            SystemNoticeKind.GuildApplicationAccepted => GameText.Format("chat.notice.guild_application_accepted", new TextArg("guild", a0)),
            SystemNoticeKind.GuildApplicationDeclined => GameText.Format("chat.notice.guild_application_declined", new TextArg("guild", a0)),
            SystemNoticeKind.GuildApplicationExists => GameText.Format("chat.notice.guild_application_exists", new TextArg("guild", a0)),
            SystemNoticeKind.GuildApplicationLimitReached => GameText.Format("chat.notice.guild_application_limit_reached", TextArg.Digits("limit", a0)),
            SystemNoticeKind.GuildApplicationNotFound => GameText.Get("chat.notice.guild_application_not_found"),
            SystemNoticeKind.WalletFull => GameText.Format(
                a0 == "diamond" ? "chat.notice.wallet_full_diamond" : "chat.notice.wallet_full_gold", TextArg.Digits("amount", a1)),
            SystemNoticeKind.BountyAccepted => GameText.Get("chat.notice.bounty_accepted"),
            SystemNoticeKind.BountyReadyToClaim => GameText.Get("chat.notice.bounty_ready"),
            SystemNoticeKind.BountyClaimed => a0 switch
            {
                "diamond" => GameText.Format("chat.notice.bounty_claimed_diamond", TextArg.Digits("amount", a1)),
                "ticket" => GameText.Format("chat.notice.bounty_claimed_ticket", TextArg.Digits("amount", a1)),
                "gold" => GameText.Format("chat.notice.bounty_claimed", TextArg.Digits("amount", a1)),
                _ => GameText.Format("chat.notice.bounty_claimed", TextArg.Digits("amount", a0)),
            },
            SystemNoticeKind.GemCut => GameText.Format("chat.notice.gem_cut", new TextArg("gems", GemText.Names(line.Args))),
            SystemNoticeKind.Unsaddled => GameText.Get("chat.notice.unsaddled"),
            SystemNoticeKind.EnteredElsewhere => GameText.Get("chat.notice.entered_elsewhere"),
            SystemNoticeKind.HostClosedWorld => GameText.Get("chat.notice.host_closed"),
            SystemNoticeKind.SentOutByHost => GameText.Get("chat.notice.sent_out"),
            SystemNoticeKind.HomeSet => GameText.Get("chat.notice.home_set"),
            SystemNoticeKind.QuestCompleted => GameText.Format("chat.notice.quest_completed", new TextArg("quest", GameText.Get("quest." + a0 + ".title"))),
            SystemNoticeKind.QuestReady => GameText.Format("chat.notice.quest_ready", new TextArg("quest", GameText.Get("quest." + a0 + ".title"))),
            SystemNoticeKind.AchievementEarned => GameText.Format("chat.notice.achievement_earned", new TextArg("achievement", AchievementText.Name(a0))),
            SystemNoticeKind.GuildAchievement => GameText.Format("chat.notice.guild_achievement", new TextArg("name", a0), new TextArg("achievement", AchievementText.Name(a1))),
            SystemNoticeKind.None => string.Empty,
            _ => NumberText.Ungrouped((byte)line.NoticeKind),
        };
    }

    // The name of the known village at a tile a notice gives as two numbers.
    private static string? VillageNear(KnownVillages? villages, string x, string y) =>
        villages is not null &&
        int.TryParse(x, NumberStyles.AllowLeadingSign, NumberFormatInfo.InvariantInfo, out int tileX) &&
        int.TryParse(y, NumberStyles.AllowLeadingSign, NumberFormatInfo.InvariantInfo, out int tileY)
            ? villages.NameNear(tileX, tileY)
            : null;

    // Written out so the unused-key guard sees every sentence. A notice without a reason comes from party chat with no party.
    private static string PartyRefusalKey(string reason) => reason switch
    {
        PartyRefusal.Full => "chat.notice.party_refused.full",
        PartyRefusal.NotLeader => "chat.notice.party_refused.not_leader",
        PartyRefusal.NotMember => "chat.notice.party_refused.not_member",
        PartyRefusal.Self => "chat.notice.party_refused.self",
        PartyRefusal.NoParty or "" => "chat.notice.party_refused.no_party",
        _ => "chat.notice.party_refused.unavailable",
    };

    /// <summary>Localizes a guild rank sent as its number (ADR-060).</summary>
    /// <param name="rank">The <see cref="GuildRank"/> number.</param>
    /// <returns>The rank's name.</returns>
    internal static string RankName(string rank) => rank switch
    {
        "3" => GameText.Get("social.rank.leader"),
        "2" => GameText.Get("social.rank.officer"),
        _ => GameText.Get("social.rank.member"),
    };

    /// <summary>Gets the label of the input row's channel.</summary>
    /// <param name="channel">The input channel.</param>
    /// <param name="whisperTarget">The whisper target.</param>
    /// <returns>The label.</returns>
    internal static string InputLabel(ChatChannel channel, string whisperTarget) => channel switch
    {
        ChatChannel.World => GameText.Get("chat.channel.world"),
        ChatChannel.Whisper => GameText.Format("chat.channel.whisper", new TextArg("name", whisperTarget)),
        ChatChannel.Guild => GameText.Get("chat.channel.guild"),
        ChatChannel.Party => GameText.Get("chat.channel.party"),
        ChatChannel.None => GameText.Get("chat.channel.nearby"),
        ChatChannel.Nearby => GameText.Get("chat.channel.nearby"),
        ChatChannel.System => GameText.Get("chat.channel.nearby"),
        _ => GameText.Get("chat.channel.nearby"),
    };

    /// <summary>Gets a tab's label.</summary>
    /// <param name="tab">The tab.</param>
    /// <returns>The label.</returns>
    internal static string TabLabel(ChatTab tab) => tab switch
    {
        ChatTab.World => GameText.Get("chat.tab.world"),
        ChatTab.Nearby => GameText.Get("chat.tab.nearby"),
        ChatTab.Whisper => GameText.Get("chat.tab.whisper"),
        ChatTab.Guild => GameText.Get("chat.tab.guild"),
        ChatTab.System => GameText.Get("chat.tab.system"),
        ChatTab.All => GameText.Get("chat.tab.all"),
        _ => GameText.Get("chat.tab.all"),
    };
}
