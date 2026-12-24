// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social.Tabs;

/// <summary>
/// Invites &amp; Join Applications tab (ADR-066):
/// Left column shows pending friend, guild, party and war offers (Accept / Decline via chat notice offers);
/// Right column shows incoming Guild Join Applications for Officers and Leaders (Accept / Decline).
/// </summary>
internal sealed class SocialInvitesTab
{
    private const int CachedRowCapacity = 16;

    private readonly List<ChatLine> _offers = new(16);
    private readonly CachedText[] _offerHeadlines = CreateCachedTexts(CachedRowCapacity);
    private readonly CachedText[] _offerSubs = CreateCachedTexts(CachedRowCapacity);
    private readonly CachedLabel<(ulong Power, byte ClassId, long Bucket, int Version)>[] _appSubs = CachedLabel<(ulong Power, byte ClassId, long Bucket, int Version)>.Rows(CachedRowCapacity);

    private static CachedText[] CreateCachedTexts(int count)
    {
        CachedText[] array = new CachedText[count];
        for (int i = 0; i < count; i++)
        {
            array[i] = new CachedText();
        }

        return array;
    }

    // Friend, guild, party and war offers are all answered here; trade and duel requests are over too soon to be listed.
    private static bool IsInvitation(SystemNoticeKind kind) => kind is
        SystemNoticeKind.FriendInvite or SystemNoticeKind.GuildInvite or SystemNoticeKind.PartyInvite or
        SystemNoticeKind.GuildWarChallenge or SystemNoticeKind.GuildWarSignUp;

    internal static (string Headline, string Sub) Keys(SystemNoticeKind kind)
    {
        if (kind is SystemNoticeKind.GuildInvite or SystemNoticeKind.PartyInvite)
        {
            return kind == SystemNoticeKind.GuildInvite
                ? ("social.invites.guild_from", "social.invites.guild_sub")
                : ("social.invites.party_from", "social.invites.party_sub");
        }

        if (kind is SystemNoticeKind.GuildWarChallenge or SystemNoticeKind.GuildWarSignUp)
        {
            return kind == SystemNoticeKind.GuildWarChallenge
                ? ("social.invites.war_from", "social.invites.war_sub")
                : ("social.invites.signup_from", "social.invites.signup_sub");
        }

        return ("social.invites.friend_from", "social.invites.friend_sub");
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

    public int CountPendingBadges(SocialSnapshot snapshot, ChatPanelState chat)
    {
        int invites = this.CollectOpenOffers(chat.Log, _offers);
        int apps = snapshot.InGuild && snapshot.MyRank >= GuildRank.Officer
            ? snapshot.ApplicationsOrEmpty.Count
            : 0;
        return invites + apps;
    }

    public static void ComputeRects(
        in RectangleF content,
        float scale,
        out RectangleF leftPane,
        out RectangleF invitesListRect,
        out RectangleF rightPane,
        out RectangleF appsListRect)
    {
        SocialModalLayout.SplitColumns(content, scale, out leftPane, out rightPane);
        float pad = MathF.Round(10f * scale);
        float headerH = MathF.Round(28f * scale);
        invitesListRect = new RectangleF(leftPane.X + pad, leftPane.Y + pad + headerH, leftPane.Width - (pad * 2f), leftPane.Height - (pad * 2f) - headerH);
        appsListRect = new RectangleF(rightPane.X + pad, rightPane.Y + pad + headerH, rightPane.Width - (pad * 2f), rightPane.Height - (pad * 2f) - headerH);
    }

    private static void ComputeRowActionButtons(in RectangleF rowRect, float scale, out RectangleF acceptRect, out RectangleF declineRect)
    {
        float btnW = MathF.Round(66f * scale);
        float btnH = MathF.Round(24f * scale);
        float gap = MathF.Round(6f * scale);
        float by = MathF.Floor(rowRect.Y + ((rowRect.Height - btnH) * 0.5f));
        declineRect = new RectangleF(rowRect.Right - 8f - btnW, by, btnW, btnH);
        acceptRect = new RectangleF(declineRect.X - gap - btnW, by, btnW, btnH);
    }

    public bool HandleClick(
        ISocialSession social,
        IChatSession? chatSession,
        SocialModalState state,
        ChatPanelState chat,
        in RectangleF content,
        float scale,
        Vector2 mouse)
    {
        ComputeRects(content, scale, out RectangleF leftPane, out RectangleF invitesListRect, out RectangleF rightPane, out RectangleF appsListRect);
        float rowH = MathF.Round(48f * scale);

        if (invitesListRect.Contains(mouse))
        {
            _ = this.CollectOpenOffers(chat.Log, _offers);
            int visible = Math.Max(1, (int)(invitesListRect.Height / rowH));
            int offset = Math.Clamp(state.ScrollRows, 0, Math.Max(0, _offers.Count - visible));
            float rowW = _offers.Count > visible ? invitesListRect.Width - MathF.Round(10f * scale) : invitesListRect.Width;
            int idx = offset + (int)((mouse.Y - invitesListRect.Y) / rowH);
            if ((uint)idx < (uint)_offers.Count)
            {
                RectangleF rowRect = new(invitesListRect.X, invitesListRect.Y + ((idx - offset) * rowH), rowW, rowH - 2f);
                ComputeRowActionButtons(rowRect, scale, out RectangleF acceptRect, out RectangleF declineRect);
                ChatLine line = _offers[idx];
                if (acceptRect.Contains(mouse) && chatSession is not null)
                {
                    chat.CloseOffer(line);
                    _ = chatSession.TryAnswer(line.NoticeId, true);
                    return true;
                }

                if (declineRect.Contains(mouse) && chatSession is not null)
                {
                    chat.CloseOffer(line);
                    _ = chatSession.TryAnswer(line.NoticeId, false);
                    return true;
                }
            }

            return true;
        }

        SocialSnapshot snapshot = social.Snapshot;
        if (snapshot.InGuild && snapshot.MyRank >= GuildRank.Officer && appsListRect.Contains(mouse))
        {
            IReadOnlyList<GuildApplicationEntry> apps = snapshot.ApplicationsOrEmpty;
            int visible = Math.Max(1, (int)(appsListRect.Height / rowH));
            int offset = Math.Clamp(state.SecondaryScrollRows, 0, Math.Max(0, apps.Count - visible));
            float rowW = apps.Count > visible ? appsListRect.Width - MathF.Round(10f * scale) : appsListRect.Width;
            int idx = offset + (int)((mouse.Y - appsListRect.Y) / rowH);
            if ((uint)idx < (uint)apps.Count)
            {
                RectangleF rowRect = new(appsListRect.X, appsListRect.Y + ((idx - offset) * rowH), rowW, rowH - 2f);
                ComputeRowActionButtons(rowRect, scale, out RectangleF acceptRect, out RectangleF declineRect);
                GuildApplicationEntry app = apps[idx];
                if (acceptRect.Contains(mouse))
                {
                    _ = social.TryGuild(GuildAction.AcceptApplication, app.Name);
                    return true;
                }

                if (declineRect.Contains(mouse))
                {
                    _ = social.TryGuild(GuildAction.DeclineApplication, app.Name);
                    return true;
                }
            }

            return true;
        }

        return leftPane.Contains(mouse) || rightPane.Contains(mouse);
    }

    public bool HandleScroll(ISocialSession social, SocialModalState state, ChatPanelState chat, in RectangleF content, float scale, Vector2 mouse, int delta)
    {
        ComputeRects(content, scale, out RectangleF leftPane, out RectangleF invitesListRect, out RectangleF rightPane, out RectangleF appsListRect);
        float rowH = MathF.Round(48f * scale);

        if (leftPane.Contains(mouse))
        {
            int count = this.CollectOpenOffers(chat.Log, _offers);
            int visible = Math.Max(1, (int)(invitesListRect.Height / rowH));
            state.ScrollRows = MenuListScrollbar.StepWheel(state.ScrollRows, delta, count, visible);
            return true;
        }

        if (rightPane.Contains(mouse))
        {
            SocialSnapshot snapshot = social.Snapshot;
            int count = snapshot.InGuild && snapshot.MyRank >= GuildRank.Officer ? snapshot.ApplicationsOrEmpty.Count : 0;
            int visible = Math.Max(1, (int)(appsListRect.Height / rowH));
            state.SecondaryScrollRows = MenuListScrollbar.StepWheel(state.SecondaryScrollRows, delta, count, visible);
            return true;
        }

        return false;
    }

    public void DrawSkin(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        ISocialSession social,
        SocialModalState state,
        ChatPanelState chat,
        in RectangleF content,
        float scale,
        SocialPointer pointer)
    {
        ComputeRects(content, scale, out RectangleF leftPane, out RectangleF invitesListRect, out RectangleF rightPane, out RectangleF appsListRect);
        UiSurface.DrawCard(spriteBatch, skin, leftPane);
        UiSurface.DrawCard(spriteBatch, skin, rightPane);

        float rowH = MathF.Round(48f * scale);

        _ = this.CollectOpenOffers(chat.Log, _offers);
        int visibleInv = Math.Max(1, (int)(invitesListRect.Height / rowH));
        int offsetInv = Math.Clamp(state.ScrollRows, 0, Math.Max(0, _offers.Count - visibleInv));
        state.ScrollRows = offsetInv;
        float rowWInv = _offers.Count > visibleInv ? invitesListRect.Width - MathF.Round(10f * scale) : invitesListRect.Width;

        for (int r = 0; r < visibleInv && (offsetInv + r) < _offers.Count; r++)
        {
            RectangleF rowRect = new(invitesListRect.X, invitesListRect.Y + (r * rowH), rowWInv, rowH - 2f);
            SocialSkinPrimitives.DrawRowSlot(spriteBatch, skin, rowRect, pointer.Over(rowRect), false);
            ComputeRowActionButtons(rowRect, scale, out RectangleF acceptRect, out RectangleF declineRect);
            SocialSkinPrimitives.DrawButton(spriteBatch, skin, acceptRect, UiButtonKind.Primary, pointer.State(acceptRect));
            SocialSkinPrimitives.DrawButton(spriteBatch, skin, declineRect, UiButtonKind.Secondary, pointer.State(declineRect));
        }

        SocialSnapshot snapshot = social.Snapshot;
        if (snapshot.InGuild && snapshot.MyRank >= GuildRank.Officer)
        {
            IReadOnlyList<GuildApplicationEntry> apps = snapshot.ApplicationsOrEmpty;
            int visibleApps = Math.Max(1, (int)(appsListRect.Height / rowH));
            int offsetApps = Math.Clamp(state.SecondaryScrollRows, 0, Math.Max(0, apps.Count - visibleApps));
            state.SecondaryScrollRows = offsetApps;
            float rowWApps = apps.Count > visibleApps ? appsListRect.Width - MathF.Round(10f * scale) : appsListRect.Width;

            for (int r = 0; r < visibleApps && (offsetApps + r) < apps.Count; r++)
            {
                RectangleF rowRect = new(appsListRect.X, appsListRect.Y + (r * rowH), rowWApps, rowH - 2f);
                SocialSkinPrimitives.DrawRowSlot(spriteBatch, skin, rowRect, pointer.Over(rowRect), false);
                ComputeRowActionButtons(rowRect, scale, out RectangleF acceptRect, out RectangleF declineRect);
                SocialSkinPrimitives.DrawButton(spriteBatch, skin, acceptRect, UiButtonKind.Primary, pointer.State(acceptRect));
                SocialSkinPrimitives.DrawButton(spriteBatch, skin, declineRect, UiButtonKind.Secondary, pointer.State(declineRect));
            }
        }
    }

    public void DrawGeometry(
        GeometryBatch batch,
        ISocialSession social,
        SocialModalState state,
        ChatPanelState chat,
        in RectangleF content,
        float scale)
    {
        ComputeRects(content, scale, out _, out RectangleF invitesListRect, out _, out RectangleF appsListRect);
        float rowH = MathF.Round(48f * scale);

        _ = this.CollectOpenOffers(chat.Log, _offers);
        int visibleInv = Math.Max(1, (int)(invitesListRect.Height / rowH));
        int offsetInv = Math.Clamp(state.ScrollRows, 0, Math.Max(0, _offers.Count - visibleInv));
        if (_offers.Count > visibleInv)
        {
            RectangleF trackBounds = SocialModalLayout.ScrollbarTrackRect(invitesListRect, scale);
            MenuListScrollbar.ComputeGeometry(trackBounds.X, trackBounds.Y, trackBounds.Height, _offers.Count, visibleInv, offsetInv, out RectangleF track, out RectangleF thumb);
            batch.FillRectangle(track, UiPalette.GaugeTrack);
            batch.FillRectangle(thumb, UiPalette.TextMuted);
        }

        SocialSnapshot snapshot = social.Snapshot;
        if (snapshot.InGuild && snapshot.MyRank >= GuildRank.Officer)
        {
            IReadOnlyList<GuildApplicationEntry> apps = snapshot.ApplicationsOrEmpty;
            int visibleApps = Math.Max(1, (int)(appsListRect.Height / rowH));
            int offsetApps = Math.Clamp(state.SecondaryScrollRows, 0, Math.Max(0, apps.Count - visibleApps));
            float rowWApps = apps.Count > visibleApps ? appsListRect.Width - MathF.Round(10f * scale) : appsListRect.Width;

            for (int r = 0; r < visibleApps && (offsetApps + r) < apps.Count; r++)
            {
                GuildApplicationEntry app = apps[offsetApps + r];
                RectangleF rowRect = new(appsListRect.X, appsListRect.Y + (r * rowH), rowWApps, rowH - 2f);
                Vector2 dot = new(MathF.Floor(rowRect.X + 12f), MathF.Floor(rowRect.Y + 14f));
                batch.FillCircle(dot, 3.5f, app.Online ? UiPalette.ConfirmBorder : UiPalette.TextMuted, 12);
            }

            if (apps.Count > visibleApps)
            {
                RectangleF trackBounds = SocialModalLayout.ScrollbarTrackRect(appsListRect, scale);
                MenuListScrollbar.ComputeGeometry(trackBounds.X, trackBounds.Y, trackBounds.Height, apps.Count, visibleApps, offsetApps, out RectangleF track, out RectangleF thumb);
                batch.FillRectangle(track, UiPalette.GaugeTrack);
                batch.FillRectangle(thumb, UiPalette.TextMuted);
            }
        }
    }

    public void DrawText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        ISocialSession social,
        SocialModalState state,
        ChatPanelState chat,
        in RectangleF content,
        float scale,
        DateTimeOffset nowUtc,
        SocialPointer pointer)
    {
        ComputeRects(content, scale, out RectangleF leftPane, out RectangleF invitesListRect, out RectangleF rightPane, out RectangleF appsListRect);
        BitmapFont ui = fonts.Ui;
        BitmapFont cap = fonts.Caption;
        float pad = MathF.Round(10f * scale);
        float rowH = MathF.Round(48f * scale);

        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, ui, GameText.Get("social.invites.offers_title").AsSpan(), new Vector2(MathF.Floor(leftPane.X + pad), MathF.Floor(leftPane.Y + pad)), leftPane.Width - (pad * 2f), UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.BodyScale);

        _ = this.CollectOpenOffers(chat.Log, _offers);
        if (_offers.Count == 0)
        {
            SocialSkinPrimitives.DrawHint(spriteBatch, cap, GameText.Get("social.empty.invites"), in invitesListRect, UiPalette.TextMuted);
        }
        else
        {
            int visibleInv = Math.Max(1, (int)(invitesListRect.Height / rowH));
            int offsetInv = Math.Clamp(state.ScrollRows, 0, Math.Max(0, _offers.Count - visibleInv));
            float rowWInv = _offers.Count > visibleInv ? invitesListRect.Width - MathF.Round(10f * scale) : invitesListRect.Width;

            for (int r = 0; r < visibleInv && (offsetInv + r) < _offers.Count; r++)
            {
                ChatLine line = _offers[offsetInv + r];
                RectangleF rowRect = new(invitesListRect.X, invitesListRect.Y + (r * rowH), rowWInv, rowH - 2f);
                ComputeRowActionButtons(rowRect, scale, out RectangleF acceptRect, out RectangleF declineRect);
                float maxW = Math.Max(40f, acceptRect.X - rowRect.X - 14f);

                string a0 = line.Args.Length > 0 ? line.Args[0] : string.Empty;
                string a1 = line.Args.Length > 1 ? line.Args[1] : string.Empty;
                (string headlineKey, string subKey) = Keys(line.NoticeKind);
                // The guild invite names the guild second; the war lines name only the guild.
                bool aboutGuild = line.NoticeKind is SystemNoticeKind.GuildWarChallenge or SystemNoticeKind.GuildWarSignUp;
                TextArg headlineArg = line.NoticeKind == SystemNoticeKind.GuildInvite
                    ? new TextArg("guild", a1)
                    : new TextArg(aboutGuild ? "guild" : "name", a0);
                string headline = r < CachedRowCapacity
                    ? _offerHeadlines[r].Format(headlineKey, headlineArg)
                    : GameText.Format(headlineKey, headlineArg);
                string sub = line.NoticeKind != SystemNoticeKind.GuildInvite
                    ? GameText.Get(subKey)
                    : (r < CachedRowCapacity
                        ? _offerSubs[r].Format(subKey, new TextArg("name", a0))
                        : GameText.Format(subKey, new TextArg("name", a0)));

                SocialSkinPrimitives.DrawRowText(spriteBatch, ui, headline, new Vector2(MathF.Floor(rowRect.X + 8f), MathF.Floor(rowRect.Y + 5f)), maxW, UiPalette.TextPrimary, pointer, in rowRect, UiMetrics.BodyScale);
                NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, cap, sub.AsSpan(), new Vector2(MathF.Floor(rowRect.X + 8f), MathF.Floor(rowRect.Y + 25f)), maxW, UiPalette.TextMuted, UiPalette.TextOutline, 1f);

                UiButton.DrawLabel(spriteBatch, cap, GameText.Get("social.invites.accept"), in acceptRect, pointer.State(acceptRect), 1f);
                UiButton.DrawLabel(spriteBatch, cap, GameText.Get("social.invites.decline"), in declineRect, pointer.State(declineRect), 1f);
            }
        }

        NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, ui, GameText.Get("social.invites.apps_title").AsSpan(), new Vector2(MathF.Floor(rightPane.X + pad), MathF.Floor(rightPane.Y + pad)), rightPane.Width - (pad * 2f), UiPalette.TextPrimary, UiPalette.TextOutline, UiMetrics.BodyScale);
        SocialSnapshot snapshot = social.Snapshot;
        if (!snapshot.InGuild)
        {
            SocialSkinPrimitives.DrawHint(spriteBatch, cap, GameText.Get("social.invites.apps_no_guild"), in appsListRect, UiPalette.TextMuted);
            return;
        }

        if (snapshot.MyRank < GuildRank.Officer)
        {
            SocialSkinPrimitives.DrawHint(spriteBatch, cap, GameText.Get("social.guild.officer_only"), in appsListRect, UiPalette.TextMuted);
            return;
        }

        IReadOnlyList<GuildApplicationEntry> apps = snapshot.ApplicationsOrEmpty;
        if (apps.Count == 0)
        {
            SocialSkinPrimitives.DrawHint(spriteBatch, cap, GameText.Get("social.invites.apps_empty"), in appsListRect, UiPalette.TextMuted);
            return;
        }

        int visibleApps = Math.Max(1, (int)(appsListRect.Height / rowH));
        int offsetApps = Math.Clamp(state.SecondaryScrollRows, 0, Math.Max(0, apps.Count - visibleApps));
        float rowWApps = apps.Count > visibleApps ? appsListRect.Width - MathF.Round(10f * scale) : appsListRect.Width;

        for (int r = 0; r < visibleApps && (offsetApps + r) < apps.Count; r++)
        {
            GuildApplicationEntry app = apps[offsetApps + r];
            RectangleF rowRect = new(appsListRect.X, appsListRect.Y + (r * rowH), rowWApps, rowH - 2f);
            ComputeRowActionButtons(rowRect, scale, out RectangleF acceptRect, out RectangleF declineRect);
            float maxW = Math.Max(40f, acceptRect.X - rowRect.X - 24f);

            SocialSkinPrimitives.DrawRowText(spriteBatch, ui, app.Name, new Vector2(MathF.Floor(rowRect.X + 20f), MathF.Floor(rowRect.Y + 5f)), maxW, app.Online ? UiPalette.TextPrimary : UiPalette.TextMuted, pointer, in rowRect, UiMetrics.BodyScale);
            string sub = r < CachedRowCapacity
                ? _appSubs[r].Get((app.Power, app.ClassId, SocialTimeFormatter.LastOnlineBucket(app.AppliedUnixSeconds, nowUtc), GameText.Current.Version), _ => $"{SocialTimeFormatter.LevelAndClass(app.Power, app.ClassId)} · {SocialTimeFormatter.FormatLastOnline(app.AppliedUnixSeconds, nowUtc)}")
                : $"{SocialTimeFormatter.LevelAndClass(app.Power, app.ClassId)} · {SocialTimeFormatter.FormatLastOnline(app.AppliedUnixSeconds, nowUtc)}";
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, cap, sub.AsSpan(), new Vector2(MathF.Floor(rowRect.X + 20f), MathF.Floor(rowRect.Y + 25f)), maxW, UiPalette.TextMuted, UiPalette.TextOutline, 1f);

            UiButton.DrawLabel(spriteBatch, cap, GameText.Get("social.invites.accept"), in acceptRect, pointer.State(acceptRect), 1f);
            UiButton.DrawLabel(spriteBatch, cap, GameText.Get("social.invites.decline"), in declineRect, pointer.State(declineRect), 1f);
        }
    }
}
