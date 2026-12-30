// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Hud.Social.Guild;

/// <summary>Who the guild is: its crest, name and three facts, with guild chat and leaving or disbanding at the end.</summary>
internal sealed class GuildBanner
{
    private const float CrestInset = 12f;
    private const float TitleTop = 12f;
    private const float FactTop = 40f;
    private const float WordGap = 4f;
    private const float FactGap = 16f;

    private readonly CachedLabel<(string Tag, string Name)> _title = new();
    private readonly CachedLabel<(ushort Rank, int Version)> _rank = new();
    private readonly CachedLabel<(ulong Power, int Version)> _power = new();
    private readonly CachedLabel<(int Total, int Version)> _total = new();
    private readonly CachedLabel<(int Online, int Version)> _members = new();
    private readonly CachedLabel<(long Created, ulong Power, int Version)> _tip = new();

    public bool Press(in SocialFrame frame, in GuildLayout layout, Vector2 mouse)
    {
        SocialSnapshot snapshot = frame.Snapshot;
        if (layout.Chat.Contains(mouse))
        {
            frame.Chat.BeginGuildTyping();
            frame.State.Dismiss();
            return true;
        }

        if (!layout.Leave.Contains(mouse))
        {
            return false;
        }

        SocialConfirmKind kind = Disbands(snapshot) ? SocialConfirmKind.DisbandGuild : SocialConfirmKind.LeaveGuild;
        frame.State.OpenConfirm(kind, snapshot.GuildName);
        return true;
    }

    public void DrawSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in SocialFrame frame, in GuildLayout layout)
    {
        RectangleF banner = layout.Banner;
        UiSurface.DrawCard(spriteBatch, skin, banner);
        Vector2 crest = new(banner.X + CrestInset, banner.Y + ((banner.Height - GuildCrestPainter.Height) * 0.5f));
        GuildCrestPainter.Draw(spriteBatch, skin, GuildCrest.For(frame.Snapshot.GuildTag), crest);
        RectangleF chat = layout.Chat;
        SocialControls.Button(spriteBatch, skin, in chat, UiButtonKind.Secondary, frame.Pointer.State(in chat));
        RectangleF leave = layout.Leave;
        SocialControls.Button(spriteBatch, skin, in leave, UiButtonKind.Secondary, frame.Pointer.State(in leave));
    }

    public void DrawText(SpriteBatch spriteBatch, GameFontSet fonts, in SocialFrame frame, in GuildLayout layout)
    {
        SocialSnapshot snapshot = frame.Snapshot;
        RectangleF banner = layout.Banner;
        int version = GameText.Current.Version;
        float x = banner.X + CrestInset + GuildCrestPainter.Width + UiMetrics.Space3;
        float right = layout.Chat.X - UiMetrics.Space2;
        string title = _title.Get((snapshot.GuildTag, snapshot.GuildName), static k => $"[{k.Tag}] {k.Name}");
        SocialControls.Line(spriteBatch, fonts.Ui, title, x, banner.Y + TitleTop, right - x, UiPalette.TextPrimary, UiMetrics.TitleScale);

        float y = banner.Y + FactTop;
        float at = x;
        if (snapshot.GuildLeaderboardRank > 0)
        {
            // A guild not yet ranked has no rank to tell.
            string rank = _rank.Get(
                (snapshot.GuildLeaderboardRank, version),
                static k => GameText.Format("social.guild.bxh_rank", new TextArg("rank", k.Rank)));
            at = Fact(spriteBatch, fonts.Ui, rank, GameText.Get("social.guild.fact_rank"), at, y, right);
        }

        string power = _power.Get((snapshot.GuildTotalPower, version), static k => GameText.Numbers.Compact(k.Power));
        at = Fact(spriteBatch, fonts.Ui, power, GameText.Get("social.guild.fact_power"), at, y, right);
        string total = _total.Get((snapshot.Members.Count, version), static k => $"{k.Total}/{SocialLimits.MaxGuildMembers}");
        string members = _members.Get(
            (GuildRoster.CountOnline(snapshot), version),
            static k => GameText.Format("social.guild.fact_members", new TextArg("online", k.Online)));
        _ = Fact(spriteBatch, fonts.Ui, total, members, at, y, right);

        string tip = _tip.Get(
            (snapshot.GuildCreatedUnixSeconds, snapshot.GuildTotalPower, version),
            static k => GameText.Format(
                "social.guild.banner_tip",
                new TextArg("founded", SocialTimeFormatter.FormatFoundedDate(k.Created)),
                new TextArg("power", k.Power)));

        // The day of founding and the full numbers are the banner's tip: always more than it shows.
        if (!frame.Pointer.Over(layout.Chat) && !frame.Pointer.Over(layout.Leave))
        {
            frame.Pointer.OfferCutText(tip, 1f, 0f, in banner);
        }

        RectangleF chat = layout.Chat;
        UiButton.DrawLabel(spriteBatch, fonts.Ui, GameText.Get("social.guild.chat_btn"), in chat, frame.Pointer.State(in chat), UiMetrics.CaptionScale);
        RectangleF leave = layout.Leave;
        UiButton.DrawLabel(
            spriteBatch, fonts.Ui, GameText.Get(Disbands(snapshot) ? "social.guild.disband" : "social.guild.leave"), in leave,
            frame.Pointer.State(in leave), UiMetrics.CaptionScale);
    }

    private static bool Disbands(SocialSnapshot snapshot) => GuildMemberRights.Disbands(snapshot.MyRank, snapshot.Members.Count);

    // A light number and its muted word; returns where the next fact starts.
    private static float Fact(SpriteBatch spriteBatch, BitmapFont font, string number, string word, float x, float y, float right)
    {
        SocialControls.Line(spriteBatch, font, number, x, y, right - x, UiPalette.TextPrimary);
        float wordX = x + font.MeasureString(number, TextLayoutOptions.Default, UiMetrics.BodyScale).Width + WordGap;
        SocialControls.Line(spriteBatch, font, word, wordX, y + 2f, right - wordX, UiPalette.TextMuted, UiMetrics.CaptionScale);
        return wordX + font.MeasureString(word, TextLayoutOptions.Default, UiMetrics.CaptionScale).Width + FactGap;
    }
}
