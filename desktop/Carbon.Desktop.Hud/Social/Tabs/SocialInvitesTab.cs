// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Layout;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Social.Guilds;

namespace Carbon.Desktop.Hud.Social.Tabs;

/// <summary>The invitations page: the offers the player can answer, and the applications to their guild.</summary>
internal sealed class SocialInvitesTab : ISocialPage
{
    // More rows than a list can show.
    private const int CachedRows = 12;

    private readonly List<ChatLine> _offers = new(16);
    private readonly CachedText[] _headlines = CachedText.CreateArray(CachedRows);
    private readonly CachedText[] _offerSubs = CachedText.CreateArray(CachedRows);
    private readonly CachedLabel<(ulong Power, byte ClassId, long Bucket, int Version)>[] _applicationSubs =
        CachedLabel<(ulong Power, byte ClassId, long Bucket, int Version)>.Rows(CachedRows);

    // An answered row leaves and the next one slides into its buttons.
    private readonly UiChangeGuard<ChatLine?>[] _offerRows = Guards<ChatLine?>();
    private readonly UiChangeGuard<string?>[] _applicationRows = Guards<string?>();

    public SocialList Offers { get; } = new();

    public SocialList Applications { get; } = new();

    public void Reset()
    {
        this.Offers.Reset();
        this.Applications.Reset();
        Forget(_offerRows);
        Forget(_applicationRows);
    }

    public void Observe(in SocialFrame frame)
    {
        _ = this.CollectOpenOffers(frame.Chat.Log, _offers);
        for (int i = 0; i < CachedRows; i++)
        {
            _offerRows[i].Show(At(_offers, this.Offers.Range.First + i), frame.Seconds);
        }

        IReadOnlyList<GuildApplicationEntry> applications = ApplicationsOf(frame.Snapshot);
        for (int i = 0; i < CachedRows; i++)
        {
            _applicationRows[i].Show(NameAt(applications, this.Applications.Range.First + i), frame.Seconds);
        }
    }

    internal static (string Headline, string Sub) Keys(SystemNoticeKind kind)
    {
        if (kind == SystemNoticeKind.GuildInvite)
        {
            return ("social.invites.guild_from", "social.invites.guild_sub");
        }

        if (kind == SystemNoticeKind.PartyInvite)
        {
            return ("social.invites.party_from", "social.invites.party_sub");
        }

        if (kind == SystemNoticeKind.GuildWarChallenge)
        {
            return ("social.invites.war_from", "social.invites.war_sub");
        }

        return kind == SystemNoticeKind.GuildWarSignUp
            ? ("social.invites.signup_from", "social.invites.signup_sub")
            : ("social.invites.friend_from", "social.invites.friend_sub");
    }

    public int CollectOpenOffers(ChatLog log, List<ChatLine> output)
    {
        output.Clear();
        for (int i = log.Count - 1; i >= 0; i--)
        {
            ChatLine line = log[i];
            if (line.HasOpenOffer && IsInvitation(line.NoticeKind))
            {
                output.Add(line);
            }
        }

        return output.Count;
    }

    public int CountPendingBadges(SocialSnapshot snapshot, ChatPanelState chat) =>
        this.CollectOpenOffers(chat.Log, _offers) + ApplicationsOf(snapshot).Count;

    public bool Click(in SocialFrame frame, in RectangleF content, Vector2 mouse)
    {
        InvitesLayout layout = InvitesLayout.For(in content);
        if (this.Offers.Press(layout.Offers, mouse))
        {
            Forget(_offerRows);
            return true;
        }

        if (this.Applications.Press(layout.Applications, mouse))
        {
            Forget(_applicationRows);
            return true;
        }

        _ = this.CollectOpenOffers(frame.Chat.Log, _offers);
        UiRowList offers = this.Offers.Rows(layout.Offers, _offers.Count);
        if (offers.TryHit(mouse, out int offer) && offers.TryGetRect(offer, out RectangleF offerRow) && frame.ChatSession is { } chatSession)
        {
            (RectangleF accept, RectangleF decline) = InvitesLayout.Answers(in offerRow);
            ChatLine line = _offers[offer];
            if ((accept.Contains(mouse) || decline.Contains(mouse)) && _offerRows[(offer - offers.Range.First) % CachedRows].Takes(line, frame.Seconds))
            {
                frame.Chat.Offers.Close(line);
                _ = chatSession.TryAnswer(line.NoticeId, accept.Contains(mouse));
            }
        }

        IReadOnlyList<GuildApplicationEntry> applications = ApplicationsOf(frame.Snapshot);
        UiRowList rows = this.Applications.Rows(layout.Applications, applications.Count);
        if (rows.TryHit(mouse, out int index) && rows.TryGetRect(index, out RectangleF row))
        {
            (RectangleF accept, RectangleF decline) = InvitesLayout.Answers(in row);
            if ((accept.Contains(mouse) || decline.Contains(mouse)) &&
                _applicationRows[(index - rows.Range.First) % CachedRows].Takes(applications[index].Name, frame.Seconds))
            {
                IGuildApplicationRequests guild = frame.Social.ApplicationRequests;
                string applicant = applications[index].Name;
                _ = accept.Contains(mouse) ? guild.TryAcceptApplication(applicant) : guild.TryDeclineApplication(applicant);
            }
        }

        return layout.OffersCard.Contains(mouse) || layout.ApplicationsCard.Contains(mouse);
    }

    public void Drag(in SocialFrame frame, in RectangleF content, Vector2 mouse)
    {
        InvitesLayout layout = InvitesLayout.For(in content);
        int offer = this.Offers.Range.First;
        int application = this.Applications.Range.First;
        this.Offers.Drag(layout.Offers, mouse);
        this.Applications.Drag(layout.Applications, mouse);
        if (offer != this.Offers.Range.First)
        {
            Forget(_offerRows);
        }

        if (application != this.Applications.Range.First)
        {
            Forget(_applicationRows);
        }
    }

    public bool Wheel(in SocialFrame frame, in RectangleF content, Vector2 mouse, int notches)
    {
        InvitesLayout layout = InvitesLayout.For(in content);
        if (layout.OffersCard.Contains(mouse))
        {
            _ = this.Offers.Rows(layout.Offers, this.CollectOpenOffers(frame.Chat.Log, _offers));
            this.Offers.Wheel(notches);
            Forget(_offerRows);
            return true;
        }

        if (layout.ApplicationsCard.Contains(mouse))
        {
            _ = this.Applications.Rows(layout.Applications, ApplicationsOf(frame.Snapshot).Count);
            this.Applications.Wheel(notches);
            Forget(_applicationRows);
            return true;
        }

        return false;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in SocialFrame frame, in RectangleF content)
    {
        InvitesLayout layout = InvitesLayout.For(in content);
        UiSurface.DrawCard(spriteBatch, skin, layout.OffersCard);
        UiSurface.DrawCard(spriteBatch, skin, layout.ApplicationsCard);

        _ = this.CollectOpenOffers(frame.Chat.Log, _offers);
        UiRowList offers = this.Offers.Rows(layout.Offers, _offers.Count);
        for (int i = offers.Range.First; offers.TryGetRect(i, out RectangleF row); i++)
        {
            DrawRow(spriteBatch, skin, in row, SignOf(_offers[i].NoticeKind), frame.Pointer);
        }

        this.Offers.Draw(spriteBatch, skin, layout.Offers, frame.Pointer.Mouse, frame.Pointer.Down);

        IReadOnlyList<GuildApplicationEntry> applications = ApplicationsOf(frame.Snapshot);
        UiRowList rows = this.Applications.Rows(layout.Applications, applications.Count);
        for (int i = rows.Range.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            DrawRow(spriteBatch, skin, in row, applications[i].Online ? SocialSign.Online : SocialSign.Offline, frame.Pointer);
        }

        this.Applications.Draw(spriteBatch, skin, layout.Applications, frame.Pointer.Mouse, frame.Pointer.Down);
    }

    public void DrawText(SpriteBatch spriteBatch, NineSliceUiSkin skin, GameFontSet fonts, in SocialFrame frame, in RectangleF content)
    {
        InvitesLayout layout = InvitesLayout.For(in content);
        Header(spriteBatch, fonts, layout.OffersCard, "social.invites.offers_title");
        Header(spriteBatch, fonts, layout.ApplicationsCard, "social.invites.apps_title");
        this.DrawOffers(spriteBatch, fonts, in frame, in layout);
        this.DrawApplications(spriteBatch, fonts, in frame, in layout);
    }

    private static ChatLine? At(List<ChatLine> offers, int index) => index < offers.Count ? offers[index] : null;

    private static string? NameAt(IReadOnlyList<GuildApplicationEntry> applications, int index) =>
        index < applications.Count ? applications[index].Name : null;

    private static UiChangeGuard<T>[] Guards<T>()
    {
        UiChangeGuard<T>[] guards = new UiChangeGuard<T>[CachedRows];
        for (int i = 0; i < CachedRows; i++)
        {
            guards[i] = new UiChangeGuard<T>();
        }

        return guards;
    }

    private static void Forget<T>(UiChangeGuard<T>[] rows)
    {
        for (int i = 0; i < rows.Length; i++)
        {
            rows[i].Forget();
        }
    }

    // Friend, guild, party and war offers are all answered here; trade and duel requests are over too soon to be listed.
    private static bool IsInvitation(SystemNoticeKind kind) => kind is
        SystemNoticeKind.FriendInvite or SystemNoticeKind.GuildInvite or SystemNoticeKind.PartyInvite or
        SystemNoticeKind.GuildWarChallenge or SystemNoticeKind.GuildWarSignUp;

    private static IReadOnlyList<GuildApplicationEntry> ApplicationsOf(SocialSnapshot snapshot) =>
        snapshot.InGuild && GuildPermissions.CanManageApplications(snapshot.MyRank) ? snapshot.ApplicationsOrEmpty : [];

    private static SocialSign SignOf(SystemNoticeKind kind)
    {
        if (kind == SystemNoticeKind.FriendInvite)
        {
            return SocialSign.Friend;
        }

        return kind == SystemNoticeKind.PartyInvite ? SocialSign.Party : SocialSign.Guild;
    }

    private static void DrawRow(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF row, SocialSign sign, SocialPointer pointer)
    {
        SocialRow.Draw(spriteBatch, skin, in row, pointer.Over(in row), chosen: false);
        SocialRow.DrawSign(spriteBatch, skin, in row, sign);
        (RectangleF accept, RectangleF decline) = InvitesLayout.Answers(in row);
        SocialControls.Button(spriteBatch, skin, in accept, UiButtonKind.Primary, pointer.State(in accept));
        SocialControls.Button(spriteBatch, skin, in decline, UiButtonKind.Secondary, pointer.State(in decline));
    }

    private static void DrawAnswerLabels(SpriteBatch spriteBatch, GameFontSet fonts, in RectangleF row, SocialPointer pointer)
    {
        (RectangleF accept, RectangleF decline) = InvitesLayout.Answers(in row);
        UiButton.DrawLabel(spriteBatch, fonts.Ui, GameText.Get("social.invites.accept"), in accept, pointer.State(in accept), UiMetrics.CaptionScale);
        UiButton.DrawLabel(spriteBatch, fonts.Ui, GameText.Get("social.invites.decline"), in decline, pointer.State(in decline), UiMetrics.CaptionScale);
    }

    private static void Header(SpriteBatch spriteBatch, GameFontSet fonts, in RectangleF card, string key)
    {
        RectangleF inner = SocialModalLayout.Inner(in card);
        SocialControls.Line(spriteBatch, fonts.Ui, GameText.Get(key), inner.X, inner.Y, inner.Width, UiPalette.TextPrimary);
    }

    private void DrawOffers(SpriteBatch spriteBatch, GameFontSet fonts, in SocialFrame frame, in InvitesLayout layout)
    {
        if (this.CollectOpenOffers(frame.Chat.Log, _offers) == 0)
        {
            SocialControls.Hint(spriteBatch, fonts.Ui, GameText.Get("social.empty.invites"), layout.Offers);
            return;
        }

        UiRowList rows = this.Offers.Rows(layout.Offers, _offers.Count);
        for (int i = rows.Range.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            ChatLine line = _offers[i];
            int at = (i - rows.Range.First) % CachedRows;
            string first = line.Args.Length > 0 ? line.Args[0] : string.Empty;
            string second = line.Args.Length > 1 ? line.Args[1] : string.Empty;
            (string headlineKey, string subKey) = Keys(line.NoticeKind);

            // The guild invite names the guild second; the war lines name only the guild.
            bool aboutGuild = line.NoticeKind is SystemNoticeKind.GuildWarChallenge or SystemNoticeKind.GuildWarSignUp;
            string headline = _headlines[at].Format(
                headlineKey,
                line.NoticeKind == SystemNoticeKind.GuildInvite ? new TextArg("guild", second) : new TextArg(aboutGuild ? "guild" : "name", first));
            string sub = line.NoticeKind == SystemNoticeKind.GuildInvite
                ? _offerSubs[at].Format(subKey, new TextArg("name", first))
                : GameText.Get(subKey);
            SocialRow.DrawLines(
                spriteBatch, fonts.Ui, in row, InvitesLayout.Answers(in row).Accept.X - UiMetrics.Space2, headline, UiPalette.TextPrimary, sub,
                frame.Pointer);
            DrawAnswerLabels(spriteBatch, fonts, in row, frame.Pointer);
        }
    }

    private void DrawApplications(SpriteBatch spriteBatch, GameFontSet fonts, in SocialFrame frame, in InvitesLayout layout)
    {
        SocialSnapshot snapshot = frame.Snapshot;
        IReadOnlyList<GuildApplicationEntry> applications = ApplicationsOf(snapshot);
        if (applications.Count == 0)
        {
            string key = !snapshot.InGuild ? "social.invites.apps_no_guild"
                : !GuildPermissions.CanManageApplications(snapshot.MyRank) ? "social.guild.officer_only"
                : "social.invites.apps_empty";
            SocialControls.Hint(spriteBatch, fonts.Ui, GameText.Get(key), layout.Applications);
            return;
        }

        int version = GameText.Current.Version;
        UiRowList rows = this.Applications.Rows(layout.Applications, applications.Count);
        for (int i = rows.Range.First; rows.TryGetRect(i, out RectangleF row); i++)
        {
            GuildApplicationEntry application = applications[i];
            int at = (i - rows.Range.First) % CachedRows;
            string sub = _applicationSubs[at].Get(
                (application.Power, application.ClassId, SocialTimeFormatter.LastOnlineBucket(application.AppliedUnixSeconds, frame.NowUtc), version),
                static k => $"{SocialTimeFormatter.LevelAndClass(k.Power, k.ClassId)} · {SocialTimeFormatter.FormatBucket(k.Bucket)}");
            SocialRow.DrawLines(
                spriteBatch, fonts.Ui, in row, InvitesLayout.Answers(in row).Accept.X - UiMetrics.Space2, application.Name,
                application.Online ? UiPalette.TextPrimary : UiPalette.TextMuted, sub, frame.Pointer);
            DrawAnswerLabels(spriteBatch, fonts, in row, frame.Pointer);
        }
    }
}
