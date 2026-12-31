// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Guilds;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Social.Guild;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Desktop.Hud.Windows.Menus;
using Carbon.Desktop.Networking.Social;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.ScreenshotTool.Previews;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The page of the player's guild (prompt 319): who it opens on, its notice and its crest.</summary>
[Collection(GameTextGroup.Name)]
public sealed class SocialGuildPageTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;
    private const string Self = "Me";

    private readonly string _language = GameText.Current.Language;
    private readonly WindowRecordStage _stage = new();

    public void Dispose()
    {
        _ = GameText.Current.SetLanguage(_language);
        _stage.Dispose();
    }

    private SocialWindow Window => _stage.Hud.SocialWindow;

    private static RectangleF Content => SocialModalLayout.ContentRect(SocialModalLayout.WindowRect(Width, Height));

    [Fact]
    public void A_guild_page_opens_on_somebody_else()
    {
        this.Open();
        GuildLayout layout = GuildLayout.For(Content, invites: true);
        ChosenMemberActions actions = ChosenMemberActions.For(
            layout.MemberCard, new GuildMemberEntry("Bao", GuildRank.Officer, Online: true),
            GuildRank.Leader, self: false);

        _ = this.Window.HandlePointer(new HudWindowInput(WindowRecordStage.Middle(actions.Transfer), Width, Height, LeftPressed: true));

        (this.Window.State.ConfirmKind, this.Window.State.ConfirmTarget).Should().Be((SocialConfirmKind.TransferLeader, "Bao"));
    }

    [Fact]
    public void Drawing_a_page_chooses_nobody()
    {
        this.Open();

        this.Window.State.SelectedMemberName.Should().BeEmpty();
    }

    [Fact]
    public void The_default_chosen_member_stays_while_in_the_guild()
    {
        SocialModalState state = this.Window.State;
        GuildRoster roster = new();
        GuildMemberEntry me = new(Self, GuildRank.Leader, Online: true);
        GuildMemberEntry cid = new("Cid", GuildRank.Member, Online: true);
        GuildMemberEntry bao = new("Bao", GuildRank.Officer, Online: true);
        string Chosen(params GuildMemberEntry[] members) =>
            roster.TryGetChosen(SocialSnapshot.Empty with { Members = members }, state, Self, out GuildMemberEntry member) ? member.Name : string.Empty;

        Chosen(me, cid).Should().Be("Cid");
        Chosen(me, bao, cid).Should().Be("Cid", "somebody who sorts higher logged in");
        state.MemberSearchInput.SetText("Bao");
        Chosen(me, bao, cid).Should().Be("Cid", "a search chooses nobody");
        Chosen(me, bao).Should().Be("Bao", "Cid left the guild");
        Chosen(me, cid, bao).Should().Be("Bao");
        roster.Forget();
        Chosen(me, cid, bao).Should().Be("Cid", "a page that starts over chooses afresh");
    }

    [Theory]
    [InlineData(true, "", "social.guild.nobody_online")]
    [InlineData(false, "", null)]
    [InlineData(true, "Mai", "social.empty.search")]
    [InlineData(false, "Zed", "social.guild.no_such_member")]
    [InlineData(true, "Zed", "social.guild.no_such_member")]
    public void The_roster_says_truly_what_it_lacks(bool onlineOnly, string query, string? key)
    {
        SocialModalState state = this.Window.State;
        state.GuildOnlineOnly = onlineOnly;
        state.MemberSearchInput.SetText(query);
        SocialSnapshot snapshot = SocialSnapshot.Empty with
        {
            Members = [new(Self, GuildRank.Member, Online: true), new("Mai", GuildRank.Member, Online: false)],
        };

        IReadOnlyList<GuildMemberEntry> listed = new GuildRoster().List(snapshot, state);

        GuildRoster.Missing(snapshot, listed, state.MemberSearchInput.Text, onlineOnly, Self).Should().Be(key);
    }

    [Theory]
    [InlineData("en", "World boss raid tonight at eight. Meet at the north gate of Skyhaven, bring potions, mend your armour first and please do not be late, everybody is needed!", false)]
    [InlineData("vi", "Tối thứ Bảy lúc 20:00 cả bang tập trung ở cổng bắc Vân Thành để săn trùm thế giới. Mang theo thuốc hồi máu, sửa giáp trước và đừng đến muộn nhé các bạn của tôi!", false)]
    [InlineData("vi", "WWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWWW", true)]
    public void The_longest_notice_stays_in_its_card(string code, string notice, bool cut)
    {
        ArgumentNullException.ThrowIfNull(notice);
        notice.Length.Should().BeLessThanOrEqualTo(SocialLimits.MaxGuildNoticeLength);
        _ = GameText.Current.SetLanguage(code);
        using BitmapFont font = PriceLineFitTests.Bake(code);
        using GraphicsDevice device = new(FrameRecorder.Create());
        using SpriteBatch sprites = new(device);
        GuildLayout layout = GuildLayout.For(Content, invites: true);

        sprites.Begin();
        bool dots = new NoticeLines().Draw(sprites, font, notice, layout.NoticeText, UiPalette.TextPrimary);
        sprites.End();

        dots.Should().Be(cut);
        float bottom = layout.NoticeText.Y + ((NoticeLines.Count - 1) * NoticeLines.Pitch) + (font.LineHeight * UiMetrics.CaptionScale);
        bottom.Should().BeLessThanOrEqualTo(layout.NoticeCard.Bottom);
    }

    [Theory]
    [InlineData("RL", 3, "Crown")]
    [InlineData("KN", 0, "Tower")]
    [InlineData("ABCD", 1, "Tower")]
    public void A_crest_is_the_same_for_the_same_tag(string tag, int field, string device)
    {
        ArgumentNullException.ThrowIfNull(tag);
        GuildCrest crest = GuildCrest.For(tag);

        (crest.Field, crest.Device.ToString()).Should().Be((field, device));
        GuildCrest.For(tag.ToLowerInvariant()).Should().Be(crest, "a tag typed in small letters becomes that tag");
    }

    private void Open()
    {
        SampleSocial.PushGuild((SocialSession)_stage.World.Social, Self, inGuild: true, nowUnix: 1_800_000_000L);
        this.Window.Open(SocialTab.Guild);
        _stage.World.Inner.ActiveCharacterName.Returns(Self);
        this.Window.Update(0f);
        _stage.Draw(this.Window, Width, Height);
    }
}
