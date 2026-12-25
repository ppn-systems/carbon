// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Hud.Party;
using Carbon.Graphics.Batching.Common;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Input;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Chat;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World.Achievements;
using Carbon.Desktop.Hud.Codex;
using Carbon.Progression.Achievements;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Client-only screenshot aids driven by <see cref="DesktopOptions"/> (<c>CARBON_CAPTURE_MOUSE</c>,
/// <c>CARBON_OPEN_PANEL</c>, <c>CARBON_UI_PREVIEW</c>). Visual only, except <c>title:</c> (ADR-108), which chooses an earned title.
/// </summary>
internal sealed class ScreenshotAids(DesktopOptions options)
{
    private readonly HudSayingPreview _sayings = new();
    private readonly DuelPreview _duels = new();
    private bool _titleSent;
    private bool _stackedPreviewed;
    private bool _openedPanel;
    private long _nextBreakToastMs;
    private bool _chatPreviewed;
    private long _nextToastsMs;
    private bool _socialPreviewed;
    private long _nextShatterMs;
    private bool _socialRepairPreviewed;
    private int _inputFrames;
    private int _answerFrames;

    /// <summary>Pins the cursor when <c>CARBON_CAPTURE_MOUSE</c> is set, so hover states render deterministically.</summary>
    public DesktopInputFrame PinMouse(DesktopInputFrame input, HudOverlayRenderer hud)
    {
        // party-confirm: one real click on the first member's Kick button, shortly before the capture, so it shows the question.
        if (options.UiPreview == "party-confirm" && ++_inputFrames == 17)
        {
            RectangleF kick = PartyFrameWidget.KickRect(1, hud.LeftColumn.Party);
            return input with { MouseScreenPosition = new Vector2(kick.X + (kick.Width / 2f), kick.Y + (kick.Height / 2f)), LeftClickPressed = true };
        }

        return options.CaptureMouse is (float x, float y) ? input with { MouseScreenPosition = new Vector2(x, y) } : input;
    }

    /// <summary>
    /// Applies the per-frame UI aids: opens the <c>CARBON_OPEN_PANEL</c> tab once, then the <c>CARBON_UI_PREVIEW</c>
    /// state. Returns the mouse position to use for a tooltip preview, or <see langword="null"/> to keep the real one.
    /// </summary>
    public Vector2? Apply(HudOverlayRenderer? hud, IWorldSession session, int viewportWidth, int viewportHeight, CombatFeedbackTracker? feedback = null)
    {
        if (hud is not null)
        {
            this.OpenRequestedPanel(hud, session);
            this.PreviewItemBreak(hud, session, feedback);
        }

        return this.ApplyUiPreview(hud, session, viewportWidth, viewportHeight);
    }

    private void OpenRequestedPanel(HudOverlayRenderer hud, IWorldSession session)
    {
        if (!_openedPanel && string.Equals(options.OpenPanel, "character", StringComparison.OrdinalIgnoreCase))
        {
            _openedPanel = true;
            _ = hud.State.OpenOrTogglePlayerTab(session, PlayerModalTab.Character);
        }
    }

    // CARBON_UI_PREVIEW=item-break:N (ADR-035): the break toast for the item in slot N every 2 s, and its shatter shards every 0.4 s
    // so any capture frame shows them. Visual only: the item is not touched and nothing is sent.
    private void PreviewItemBreak(HudOverlayRenderer hud, IWorldSession session, CombatFeedbackTracker? feedback)
    {
        const string prefix = "item-break:";
        if (options.UiPreview is not { } preview ||
            !preview.StartsWith(prefix, StringComparison.Ordinal) ||
            !int.TryParse(preview.AsSpan(prefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out int slot) ||
            slot < 0 || slot >= PlayerInventoryLayout.TotalCapacity)
        {
            return;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(slots);
        ItemSlot item = slots[slot];
        if (item.IsEmpty)
        {
            return;
        }

        long nowMs = Environment.TickCount64;
        if (nowMs >= _nextBreakToastMs)
        {
            // Repeated every 2 s so a capture frame always holds the toast (it collapses into one with a count).
            _nextBreakToastMs = nowMs + 2000L;
            hud.PushNotification(GameText.Format("durability.broke", new TextArg("item", session.Items.GetDisplayName(item.ItemId))), NoticeTone.Error);
        }

        long now = Environment.TickCount64;
        if (feedback is not null && now >= _nextShatterMs)
        {
            _nextShatterMs = now + 400L;
            feedback.SpawnItemBreakShatter(new ItemBreakEvent(session.LocalPlayerInterpolatedPosition, item.ItemId, item.UpgradeLevel), now / 1000f);
        }
    }

    // CARBON_UI_PREVIEW=toasts: a full stack of five toasts of every tone beside the right-hand column, pushed again
    // every 4 s so any capture frame holds them. Visual only; nothing is sent.
    private void ApplyToastPreview(HudOverlayRenderer hud)
    {
        long nowMs = Environment.TickCount64;
        if (nowMs < _nextToastsMs)
        {
            return;
        }

        _nextToastsMs = nowMs + 4000L;
        hud.PushNotification(GameText.Get("refusal.bag_full"), NoticeTone.Warning);
        hud.PushNotification(GameText.Get("player_trade.request_sent"));
        hud.PushNotification(GameText.Get("duel.invite_sent"), NoticeTone.Success);
        hud.PushNotification(GameText.Get("build.trust.failed"), NoticeTone.Error);
        hud.PushNotification(GameText.Get("fishing.bag_full"), NoticeTone.Warning);
    }

    // CARBON_UI_PREVIEW=chat | chat-idle | chat-quiet (ADR-058): sample lines on every channel (a long line, Vietnamese, a whisper, system
    // lines and an offer) in the panel; "chat" opens the input line, "chat-idle" ages every line away, "chat-quiet"
    // leaves the fresh lines over the world. Visual only.
    private void ApplyChatPreview(ChatPanelState chat, bool typing, bool aged)
    {
        if (!_chatPreviewed)
        {
            _chatPreviewed = true;
            chat.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.LevelUp, Args = ["12"] });
            chat.Add(new ChatLine { Channel = ChatChannel.World, SenderId = 11UL, SenderName = "Ann", Text = "Anyone selling iron ingots? Paying 40 gold each, meet me at the Skyhaven market stall" });
            chat.Add(new ChatLine { Channel = ChatChannel.Nearby, SenderId = 12UL, SenderName = "Bao", Text = "Xin chào mọi người! Ai đi săn boss ở hang phía bắc không?" });
            chat.Add(new ChatLine { Channel = ChatChannel.Whisper, SenderId = 13UL, SenderName = "Cid", Text = "brb 5 min" });
            chat.Add(new ChatLine { Channel = ChatChannel.Whisper, SenderId = 13UL, SenderName = "Cid", Text = "ok, see you there", IsOutgoing = true });
            chat.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.BossSpawned, Args = ["crimson_overlord"] });
            chat.Add(new ChatLine { Channel = ChatChannel.World, SenderId = 14UL, SenderName = "Dax", Text = "loooooooooooooooooooooooooooooooooooooooooooooooooooooooooooong" });
            chat.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.TradeInvite, Args = ["Ann"], NoticeId = 1U });
            if (typing)
            {
                chat.SelectTab(ChatTab.World);
                chat.BeginTyping();
                foreach (char c in "Bán quặng sắt, ai mua không?")
                {
                    _ = chat.InputLine.Insert(c);
                }
            }
        }

        if (aged)
        {
            chat.Step(60f, hovered: false);
        }
    }

    // CARBON_UI_PREVIEW=social | social-guild | social-none | guild-disband (ADR-060): sample friends (online and offline) and a guild in
    // the Social panel; "social" shows the Friends tab, "social-guild" the Guild tab with a member's menu open, "social-none"
    // the Guild tab of a player in no guild (Create with its cost), "guild-disband" the question the leader's Disband asks.
    // Sample guild lines go to chat. Visual only: the sample
    // state is fed to the client's social session as if the server had pushed it; nothing is sent.
    private void ApplySocialPreview(HudOverlayRenderer hud, IWorldSession session, string preview)
    {
        if (_socialPreviewed || session.Social is not Carbon.Desktop.Networking.Social.SocialSession social)
        {
            return;
        }

        _socialPreviewed = true;
        long nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        using (Carbon.Contracts.Social.S2C.FriendList friends = new()
        {
            Names = ["Bao", "Cid", "Linh", "Dax", "Mai", "Long", "Eve"],
            Online = [1, 1, 0, 1, 0, 0, 1],
            Powers = [42_000UL, 38_000UL, 29_000UL, 45_000UL, 31_000UL, 18_000UL, 52_000UL],
            ClassIds =
            [
                (byte)HeroArchetypeClass.Vanguard,
                (byte)HeroArchetypeClass.Ranger,
                (byte)HeroArchetypeClass.Arcanist,
                (byte)HeroArchetypeClass.Vanguard,
                (byte)HeroArchetypeClass.Arcanist,
                (byte)HeroArchetypeClass.Ranger,
                (byte)HeroArchetypeClass.Arcanist,
            ],
            LastOnlineUnixSeconds = [0L, 0L, nowUnix - 1800L, 0L, nowUnix - (5L * 3600L), nowUnix - (2L * 86400L), 0L],
        })
        {
            social.OnFriendList(friends);
        }

        string self = session.ActiveCharacterName;
        bool inGuild = preview != "social-none";
        using (Carbon.Contracts.Social.S2C.GuildInfo guild = new()
        {
            Name = inGuild ? "Rồng Lửa" : string.Empty,
            Tag = inGuild ? "RL" : string.Empty,
            MyRank = inGuild ? GuildRank.Leader : GuildRank.None,
            MemberNames = inGuild ? [self, "Bao", "Cid", "Linh", "Mai", "Tuan"] : [],
            MemberRanks = inGuild ? [(byte)GuildRank.Leader, (byte)GuildRank.Officer, (byte)GuildRank.Member, (byte)GuildRank.Member, (byte)GuildRank.Officer, (byte)GuildRank.Member] : [],
            MemberOnline = inGuild ? [1, 1, 1, 0, 0, 1] : [],
            MemberPowers = inGuild ? [48_000UL, 42_000UL, 38_000UL, 29_000UL, 31_000UL, 36_000UL] : [],
            MemberClassIds = inGuild
                ?
                [
                    (byte)HeroArchetypeClass.Vanguard,
                    (byte)HeroArchetypeClass.Vanguard,
                    (byte)HeroArchetypeClass.Ranger,
                    (byte)HeroArchetypeClass.Arcanist,
                    (byte)HeroArchetypeClass.Arcanist,
                    (byte)HeroArchetypeClass.Ranger,
                ]
                : [],
            MemberLastOnlineUnixSeconds = inGuild ? [0L, 0L, 0L, nowUnix - 1800L, nowUnix - (5L * 3600L), 0L] : [],
            CreatedUnixSeconds = inGuild ? nowUnix - (45L * 86400L) : 0L,
            Notice = inGuild ? "World boss raid tonight at 20:00 — meet at Skyhaven North Gate!" : string.Empty,
            LeaderboardRank = inGuild ? (ushort)3 : (ushort)0,
            TotalPower = inGuild ? 224U : 0U,
            CreateCostGold = 10_000U,
        })
        {
            social.OnGuildInfo(guild);
        }

        if (inGuild)
        {
            using Carbon.Contracts.Social.S2C.GuildTagSync tags = new() { Replace = true, Names = [self], Tags = ["RL"] };
            social.OnGuildTagSync(tags);
        }

        ChatPanelState chat = hud.State.Chat;
        chat.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.FriendAdded, Args = ["Linh"] });
        chat.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.GuildJoined, Args = ["Tuan"] });
        chat.Add(new ChatLine { Channel = ChatChannel.Guild, SenderId = 21UL, SenderName = "Bao", Text = "Tối nay đi săn boss phía bắc nhé!" });
        chat.Add(new ChatLine { Channel = ChatChannel.System, NoticeKind = SystemNoticeKind.FriendInvite, Args = ["Dax"], NoticeId = 2U });
        hud.State.Social.Open(preview == "social" ? Carbon.Desktop.Hud.Social.SocialTab.Friends : Carbon.Desktop.Hud.Social.SocialTab.Guild);
        if (preview == "social")
        {
            hud.State.Social.SelectedFriendName = "Bao";
        }
        else if (preview == "social-guild")
        {
            hud.State.Social.SelectedMemberName = "Cid";
        }
        else if (preview == "guild-disband")
        {
            hud.State.Social.OpenConfirm(Carbon.Desktop.Hud.Social.SocialConfirmKind.DisbandGuild, "Rồng Lửa");
        }
    }

    // CARBON_UI_PREVIEW=chat-whisper | chat-answers | chat-menu | offers | social-answer | war-offer | party-confirm | party-away
    // (prompt 91): sample state for the chat, social, war and party screens. Visual only; nothing is sent.
    private bool ApplySocialRepairPreview(HudOverlayRenderer hud, IWorldSession session, string preview)
    {
        if (preview is not ("chat-whisper" or "chat-answers" or "chat-menu" or "offers" or "social-answer" or "war-offer" or "party-confirm" or "party-away"))
        {
            return false;
        }

        if (_socialRepairPreviewed)
        {
            // The window shows only answers that arrive after it was drawn open, so this one comes a few frames later.
            if (preview == "social-answer" && ++_answerFrames == 5)
            {
                hud.State.Chat.Add(Notice(SystemNoticeKind.PlayerNotFound, "Tuann"));
            }

            return true;
        }

        _socialRepairPreviewed = true;
        ChatPanelState chat = hud.State.Chat;
        if (preview == "chat-whisper")
        {
            chat.Add(new ChatLine { Channel = ChatChannel.Nearby, SenderId = 12UL, SenderName = "Bao", Text = "Xin chào mọi người!" });
            chat.SelectTab(ChatTab.Whisper);
            chat.BeginTypingOnTab();
        }
        else if (preview is "chat-answers" or "chat-menu")
        {
            chat.Add(new ChatLine { Channel = ChatChannel.World, SenderId = 11UL, SenderName = "Ann", Text = "Ai bán quặng sắt không?" });
            chat.Add(new ChatLine { Channel = ChatChannel.Party, SenderId = 12UL, SenderName = "Bao", Text = "Đợi mình ở cổng bắc nhé" });
            chat.Add(Notice(SystemNoticeKind.PlayerNotFound, "Tuann"));
            chat.Add(Notice(SystemNoticeKind.PartyRefused, "Cid", PartyRefusal.Unavailable));
            chat.Add(Notice(SystemNoticeKind.PartyRefused, "Dax", PartyRefusal.Full));
            chat.Add(Notice(SystemNoticeKind.PartyRefused, "Linh", PartyRefusal.NotLeader));
            chat.SelectTab(ChatTab.World);
            chat.BeginTypingOnTab();
            if (preview == "chat-menu")
            {
                chat.Menu.Open("Ann", new Vector2(150f, 420f), 11UL);
            }
        }
        else if (preview == "offers")
        {
            chat.Add(Offer(SystemNoticeKind.FriendInvite, 3U, "Dax"));
            chat.Add(Offer(SystemNoticeKind.PartyInvite, 4U, "Bao"));
            chat.Add(Offer(SystemNoticeKind.GuildWarChallenge, 5U, "Hắc Long", "HL"));
            hud.State.Social.Open(Carbon.Desktop.Hud.Social.SocialTab.Invites);
        }
        else if (preview == "social-answer")
        {
            this.ApplySocialPreview(hud, session, "social");
            hud.State.Social.AddFriendInput.SetText("Tuann");
        }
        else if (preview == "war-offer" && session.GuildWars is Carbon.Desktop.Networking.GuildWars.GuildWarSession wars)
        {
            using Carbon.Contracts.Social.S2C.GuildWarStatus status = new()
            {
                Phase = GuildWarPhase.Challenged,
                OpponentName = "Hắc Long",
                OpponentTag = "HL",
                Incoming = true,
                TimeLeftMs = 240_000U,
            };
            wars.OnStatus(status);
            chat.Add(Offer(SystemNoticeKind.GuildWarChallenge, 5U, "Hắc Long", "HL"));
        }
        else if (session.Parties is Carbon.Desktop.Networking.Parties.PartySession parties)
        {
            using Carbon.Contracts.Social.S2C.PartyStatus status = new()
            {
                Names = [session.ActiveCharacterName, "Bao", "Cid"],
                // party-away: one member lost the connection, so the frame says so in words.
                Online = [true, preview != "party-away", true],
                LeaderIndex = 0,
                SelfIndex = 0,
            };
            parties.OnStatus(status);
        }

        return true;
    }

    private static ChatLine Notice(SystemNoticeKind kind, params string[] args) =>
        new() { Channel = ChatChannel.System, NoticeKind = kind, Args = args };

    private static ChatLine Offer(SystemNoticeKind kind, uint id, params string[] args) =>
        new() { Channel = ChatChannel.System, NoticeKind = kind, Args = args, NoticeId = id };

    // CARBON_UI_PREVIEW=war-card | attribute-upgrade (prompt 102): a war in its fight, so the war card shows above
    // whatever else is at the top; the character panel's upgrade popup. Visual only; nothing is sent.
    private bool ApplyStackedPreview(HudOverlayRenderer hud, IWorldSession session, string preview)
    {
        if (preview == "attribute-upgrade")
        {
            // Once the player window is up, the popup of the attribute with the largest price.
            if (!_stackedPreviewed && hud.State.ShowPlayerModal)
            {
                _stackedPreviewed = true;
                hud.CharacterTab.OpenCharacterUpgradePopup(Carbon.Contracts.Entities.PrimaryAttributeId.Agility);
            }

            return true;
        }

        if (preview != "war-card" || session.GuildWars is not Carbon.Desktop.Networking.GuildWars.GuildWarSession wars)
        {
            return false;
        }

        if (!_stackedPreviewed)
        {
            _stackedPreviewed = true;
            using Carbon.Contracts.Social.S2C.GuildWarStatus status = new()
            {
                Phase = Carbon.Contracts.Social.GuildWarPhase.Fighting,
                OpponentName = "Hắc Long",
                OpponentTag = "HL",
                OwnScore = 120,
                EnemyScore = 95,
                TimeLeftMs = 600_000U,
            };
            wars.OnStatus(status);
        }

        return true;
    }

    // ADR-108 review: the codex tab and the banner of the real session; "title:<id>" shows an earned title to others.
    private void ApplyAchievementPreview(HudOverlayRenderer hud, IWorldSession session, string preview)
    {
        if (preview == "achievement-banner")
        {
            hud.PreviewAchievement("kill_100");
        }
        else if (preview == "achievements")
        {
            if (!hud.State.ShowCodexModal)
            {
                hud.Input.OpenCodexModal();
                hud.State.Codex.ActiveTab = CodexModalTab.Achievements;
                hud.State.Codex.SelectedAchievementGroup = AchievementGroup.Challenge;
            }
        }
        else if (!_titleSent && session is IAchievementSession achievements && session.Achievements.Earned.Count > 0)
        {
            _titleSent = true;
            achievements.SelectTitle(preview["title:".Length..]);
        }
    }

    private Vector2? ApplyUiPreview(HudOverlayRenderer? hud, IWorldSession session, int viewportWidth, int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (hud is not null && options.UiPreview is { Length: > 0 } statusPreview && statusPreview.StartsWith("status-", StringComparison.Ordinal))
        {
            return ApplyStatusPreview(hud, session, statusPreview, viewportWidth);
        }

        if (hud is not null && options.UiPreview is { } stackedPreview && this.ApplyStackedPreview(hud, session, stackedPreview))
        {
            return null;
        }

        if (hud is not null && options.UiPreview is "social" or "social-guild" or "social-none" or "guild-disband")
        {
            this.ApplySocialPreview(hud, session, options.UiPreview);
            return null;
        }

        if (hud is not null && options.UiPreview is { } socialRepairPreview && this.ApplySocialRepairPreview(hud, session, socialRepairPreview))
        {
            return null;
        }

        if (hud is not null && options.UiPreview is { } duel && _duels.Apply(hud, session, duel))
        {
            return null;
        }

        if (hud is not null && options.UiPreview is { } saying && _sayings.Apply(hud, session, saying))
        {
            return null;
        }

        if (hud is not null && options.UiPreview == "toasts")
        {
            this.ApplyToastPreview(hud);
            return null;
        }

        if (hud is not null && options.UiPreview is "chat" or "chat-idle" or "chat-quiet")
        {
            this.ApplyChatPreview(hud.State.Chat, typing: options.UiPreview == "chat", aged: options.UiPreview == "chat-idle");
            return null;
        }

        if (hud is not null && options.UiPreview is { } achievementPreview &&
            (achievementPreview is "achievements" or "achievement-banner" || achievementPreview.StartsWith("title:", StringComparison.Ordinal)))
        {
            this.ApplyAchievementPreview(hud, session, achievementPreview);
            return null;
        }

        if (hud is not null && string.Equals(options.UiPreview, "level-up", StringComparison.Ordinal))
        {
            // Level-up banner review: held on screen for the character's current level (visual only).
            hud.PreviewLevelUp(session);
            return null;
        }

        if (hud is not null && options.UiPreview is "offline" or "reconnecting" or "signed-out")
        {
            // Server link banner review: the session stays connected, only the banner's state is replaced.
            hud.State.LinkPreview = options.UiPreview switch
            {
                "offline" => SessionLinkState.Offline,
                "reconnecting" => SessionLinkState.Reconnecting,
                _ => SessionLinkState.SignedOut,
            };
            return null;
        }

        if (hud is not null && string.Equals(options.UiPreview, "death", StringComparison.Ordinal))
        {
            // ADR-031 death screen review: a sample slime kill (visual only, nothing is sent).
            hud.State.DeathPreview = new DeathView(DeathCause.Monster, 0, "monster.wild_slime.name", ReviveDiamonds: 1);
            return null;
        }

        // focus:N presses Tab N times in the window the scenario opened, so what follows the keyboard can be reviewed.
        if (hud is not null && options.UiPreview is { } focus && focus.StartsWith("focus:", StringComparison.Ordinal) &&
            hud.Input.FocusedRect is null && int.TryParse(focus.AsSpan("focus:".Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out int presses))
        {
            for (int i = 0; i < presses; i++)
            {
                hud.Input.MoveFocus(session, backwards: false, viewportWidth, viewportHeight);
            }

            return null;
        }

        if (hud is null || options.UiPreview is not { Length: > 0 } preview || !preview.StartsWith("inventory", StringComparison.Ordinal))
        {
            return null;
        }

        hud.State.ShowPlayerModal = true;
        hud.State.ActivePlayerTab = PlayerModalTab.Inventory;
        int colon = preview.IndexOf(':', StringComparison.Ordinal);
        if (colon < 0 ||
            !int.TryParse(preview.AsSpan(colon + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int slot) ||
            slot < 0 || slot >= PlayerInventoryLayout.TotalCapacity)
        {
            return null;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(slots);
        string mode = preview[..colon];
        if (mode == "inventory-tooltip")
        {
            return hud.GetInventorySlotCenter(slot, viewportWidth, viewportHeight);
        }

        if (!hud.InventoryDialog.IsOpen && !slots[slot].IsEmpty && mode == "inventory-split")
        {
            _ = hud.InventoryDialog.OpenSplit(slot, in slots[slot]);
        }
        else if (!hud.InventoryDialog.IsOpen && !slots[slot].IsEmpty && mode == "inventory-destroy")
        {
            hud.InventoryDialog.OpenConfirmDestroy(slot, in slots[slot]);
        }

        return null;
    }

    /// <summary>
    /// <c>status-hover:N</c> hovers the N-th status icon; <c>status-details:N</c> opens its details panel (ADR-029).
    /// </summary>
    private static Vector2? ApplyStatusPreview(HudOverlayRenderer hud, IWorldSession session, string preview, int viewportWidth)
    {
        int colon = preview.IndexOf(':', StringComparison.Ordinal);
        if (colon < 0 ||
            !int.TryParse(preview.AsSpan(colon + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int index) ||
            index < 0 || index >= session.LocalStatusEffects.Count)
        {
            return null;
        }

        Vector2 centre = hud.GetStatusIconCenter(index, viewportWidth);
        if (preview.StartsWith("status-details", StringComparison.Ordinal))
        {
            if (!hud.Input.IsStatusEffectDetailsOpen)
            {
                hud.OpenStatusEffectDetails(session.LocalStatusEffects[index].EffectId);
            }

            return null;
        }

        return centre;
    }
}
