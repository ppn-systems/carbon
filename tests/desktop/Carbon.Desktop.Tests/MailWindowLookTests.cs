// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Social.Mail;
using Carbon.Desktop.Hud.Windows.Menus;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Items.Containers;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the redrawn mailbox shows and keeps (prompt 334).</summary>
[Collection("GameText")]
public sealed class MailWindowLookTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    private readonly SubstituteWorldSession _session = new();
    private readonly ManualClock _clock = new();
    private readonly HudOverlayRenderer _hud;
    private readonly MailContents _contents = new(
        0, 1, [new MailEntry(1UL, false, false, "Ann", "hi", 5L, 60, [])], 20L, 30L, 2, 100_000L);

    public MailWindowLookTests()
    {
        _session.Inner.Items.Returns(new SyncedItemCatalog());
        _session.Inner.LocalPlayerGold.Returns(1_000L);
        _session.Inner.Mail.TryRead(default).ReturnsForAnyArgs(true);
        _session.Inner.Mail.TryClaim(default).ReturnsForAnyArgs(true);
        _hud = new HudOverlayRenderer(_session, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), new HudUiState(), time: _clock);
        this.Window.Show(_contents);
    }

    private MailWindow Window => _hud.MailWindow;

    private static MailLayout Layout => MailLayout.For(Width, Height);

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_session).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void AnUnreadLetter_IsToldByMoreThanColour()
    {
        using GeometryCapture capture = new();

        Vector2[] shut = [.. capture.Draw(b => EnvelopeGlyph.Draw(b, new Vector2(50f, 50f), 28f, 0f, parcel: false)).Select(static v => v.Position)];
        Vector2[] open = [.. capture.Draw(b => EnvelopeGlyph.Draw(b, new Vector2(50f, 50f), 28f, 1f, parcel: false)).Select(static v => v.Position)];

        open.Should().NotEqual(shut, "the shapes differ, not only the colours");
        open.Min(static p => p.Y).Should().BeLessThan(shut.Min(static p => p.Y), "the flap stands up");
    }

    [Fact]
    public void Send_WithoutARecipient_IsOffAndSaysWhy()
    {
        this.Window.View.Tab = MailTab.Write;
        HudFocusTargets targets = new();

        this.Window.CollectFocus(targets, _session, Width, Height);
        Enumerable.Range(0, targets.Count).Select(i => targets[i]).Should().NotContain(Layout.Send);

        this.Window.View.Recipient.SetText("Bob");
        targets.Clear();
        this.Window.CollectFocus(targets, _session, Width, Height);
        Enumerable.Range(0, targets.Count).Select(i => targets[i]).Should().Contain(Layout.Send);
        GameText.Get("mail.need_recipient").Should().NotBe("mail.need_recipient");
    }

    [Fact]
    public void APressWhileTheSealBreaks_OnlyEndsTheBreaking()
    {
        this.Click(Layout.Letter(0));
        this.Window.View.Moments.Follow(_contents, 0f);
        this.Window.View.Moments.IsOpening(1UL).Should().BeTrue();

        this.Click(Layout.Claim);

        this.Window.View.Moments.IsOpening(1UL).Should().BeFalse();
        _session.Inner.Mail.DidNotReceiveWithAnyArgs().TryClaim(default);
    }

    [Fact]
    public void TheSealBreaksForItsTime_AndAClaimIsSeenOnlyOnceTheServerSaysSo()
    {
        MailMoments moments = new();
        moments.Open(1UL);
        moments.Follow(_contents, 10f);
        moments.Opening(10f + (MailMoments.OpenSeconds * 0.5f)).Should().BeApproximately(0.5f, 0.01f);
        moments.Follow(_contents, 10f + MailMoments.OpenSeconds);
        moments.IsOpening(1UL).Should().BeFalse();

        moments.Claim(_contents.Letters[0]);
        moments.Follow(_contents, 11f);
        moments.Claimed.Should().Be(0UL, "the letter still holds its gold");

        MailContents emptied = _contents with { Letters = [_contents.Letters[0] with { Gold = 0L }] };
        moments.Follow(emptied, 12f);
        moments.Claimed.Should().Be(1UL);
        moments.TakenGold.Should().Be(5L);
        moments.Rising(12f + MailMoments.ClaimSeconds).Should().BeApproximately(1f, 0.001f);
    }

    [Fact]
    public void Delete_CannotBePressed_WhileTheParcelLeaves()
    {
        MailContents emptied = _contents with { Letters = [_contents.Letters[0] with { Read = true, Gold = 0L }] };
        this.Window.View.Selected = 1UL;
        this.Window.View.Moments.Claim(_contents.Letters[0]);
        this.Window.Show(emptied);
        this.Window.View.Moments.Follow(emptied, 1f);
        HudFocusTargets targets = new();

        this.Click(Layout.Delete);
        this.Window.CollectFocus(targets, _session, Width, Height);

        _session.Inner.Mail.DidNotReceiveWithAnyArgs().TryDelete(default);
        Enumerable.Range(0, targets.Count).Select(i => targets[i]).Should().NotContain(Layout.Delete);

        this.Window.View.Moments.Follow(emptied, 1f + MailMoments.ClaimSeconds);
        this.Click(Layout.Delete);
        _session.Inner.Mail.Received(1).TryDelete(1UL);
    }

    [Fact]
    public void TheClaimedMark_AndTheCountOfUnread_HaveWordsInBothLanguages()
    {
        string language = GameText.Current.Language;
        try
        {
            foreach (string code in new[] { "en", "vi" })
            {
                _ = GameText.Initialize(code);
                foreach (string key in new[] { "mail.claimed_mark", "mail.all_read", "mail.unread_count" })
                {
                    GameText.Get(key).Should().NotBe(key);
                }
            }
        }
        finally
        {
            _ = GameText.Current.SetLanguage(language);
        }
    }

    [Theory]
    [InlineData("", 80L, 80L)]
    [InlineData("500", 90L, 590L)]
    [InlineData("49", 80L, 129L)]
    public void TheNewLettersCost_ChargesEachStackAndTwoPercentOfTheGold_RoundedDown(string gold, long postage, long total)
    {
        MailViewState view = this.Window.View;
        view.Toggle(0, new ItemSlot(4U, 1));
        view.Toggle(1, new ItemSlot(5U, 1));
        view.Gold.SetText(gold);
        using BitmapFont font = UnevenFont.Create();
        MailLayout layout = Layout;

        view.Labels.Refresh(_contents, view, Substitute.For<IWorldInventoryView>(), font, in layout);

        (view.Labels.Postage, view.Labels.Total).Should().Be((postage, total));
    }

    [Fact]
    public void Delete_IsNotWhereClaimWas() => (Layout.Delete.Right <= Layout.Claim.X).Should().BeTrue();

    private void Click(RectangleF drawn)
    {
        _clock.Advance(TimeSpan.FromSeconds(0.5));
        this.Window.HandleInput(_session, new HudWindowInput(drawn.Center, Width, Height, LeftPressed: true));
    }
}
