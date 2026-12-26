// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Hud.Social;
using Carbon.Desktop.Hud.Social.Guild;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Desktop.Hud.Windows;
using Carbon.Desktop.Networking.Social;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.ScreenshotTool.Previews;
using FluentAssertions;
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
            layout.MemberCard, new Carbon.Desktop.Abstractions.Social.GuildMemberEntry("Bao", GuildRank.Officer, Online: true),
            GuildRank.Leader, self: false);

        _ = this.Window.HandlePointer(_stage.World, new HudWindowInput(WindowRecordStage.Middle(actions.Transfer), Width, Height, LeftPressed: true));

        (this.Window.State.ConfirmKind, this.Window.State.ConfirmTarget).Should().Be((SocialConfirmKind.TransferLeader, "Bao"));
    }

    [Fact]
    public void Drawing_a_page_chooses_nobody()
    {
        this.Open();

        this.Window.State.SelectedMemberName.Should().BeEmpty();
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
        bool dots = NoticeLines.Draw(sprites, font, notice, layout.NoticeText, UiPalette.TextPrimary);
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
        this.Window.Update(_stage.World.Social, Self, 0f);
        _stage.Draw(this.Window, Width, Height);
    }
}
