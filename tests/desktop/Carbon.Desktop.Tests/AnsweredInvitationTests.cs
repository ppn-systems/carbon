// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Gameplay.Duels;
using Carbon.Desktop.Gameplay.Parties;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Elements.Notices;
using Carbon.Desktop.Hud.Social.Invitations;
using Carbon.Desktop.Input;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>An invitation that is no longer open takes the buttons of its chat line with it.</summary>
public sealed class AnsweredInvitationTests : IDisposable
{
    // Far enough ahead that no run of the suite reaches it.
    private static readonly DateTimeOffset s_later = new(2100, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private const int Width = 1280;
    private const int Height = 720;

    private readonly SubstituteWorldSession _world = new();
    private readonly IWorldSession _session;
    private readonly HudUiState _state = new();
    private readonly HudOverlayRenderer _hud;
    private readonly DuelInteraction _duels;
    private readonly PlayerTradeDriver _trade;
    private readonly PartyInteraction _party;
    private uint _notices;

    public AnsweredInvitationTests()
    {
        _session = _world.Inner;
        _hud = new HudOverlayRenderer(_session, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), _state);
        _duels = new DuelInteraction(_world, ((IWorldSession)_world).Duels, _hud, new AutomationOptions());
        _trade = new PlayerTradeDriver(_world, _hud, TimeProvider.System);
        _party = new PartyInteraction(_world, ((IWorldSession)_world).Parties, ((IWorldSession)_world).Chat, _hud, new AutomationOptions());
        _session.RemoteEntities.Returns([]);
        _session.Duels.Current.Returns((DuelView?)null);
        _session.PlayerTrade.Invites.Returns([]);
        _session.PlayerTrade.Active.Returns((PlayerTradeView?)null);
    }

    public void Dispose()
    {
        _hud.Dispose();
        ((IAsyncDisposable)_world).DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DuelInvitation_AnsweredOnTheCard_ClosesTheChatLine(bool accept)
    {
        this.DuelIs(Invitation());
        ChatLine line = this.Offered(SystemNoticeKind.DuelInvite, "Ann");
        _duels.Sync(1);
        this.ArrangeCards();
        _session.Duels.TryAccept(Arg.Any<ulong>()).Returns(true);
        _session.Duels.TryDecline(Arg.Any<ulong>()).Returns(true);

        _duels.HandleHudClick(this.Click(this.ButtonOfTheFirstCard(accept)), Width, Height).Should().BeTrue();
        _session.Duels.Received(accept ? 1 : 0).TryAccept(7UL);
        _session.Duels.Received(accept ? 0 : 1).TryDecline(7UL);
        _duels.Sync(2);

        line.HasOpenOffer.Should().BeFalse();
    }

    [Fact]
    public void DuelInvitation_ThatIsOverOnTheServer_ClosesTheChatLine()
    {
        this.DuelIs(Invitation());
        ChatLine line = this.Offered(SystemNoticeKind.DuelInvite, "Ann");
        _duels.Sync(1);
        _duels.Sync(2);
        line.HasOpenOffer.Should().BeTrue("the invitation still waits");

        this.DuelIs(null);
        _duels.Sync(3);

        line.HasOpenOffer.Should().BeFalse();
    }

    [Fact]
    public void DuelInvitation_ThatGivesWayToAnother_ClosesTheLineOfTheFirstSenderOnly()
    {
        _session.RemoteEntities.Returns([Player(7UL, "Ann"), Player(8UL, "Bo")]);
        this.DuelIs(Invitation());
        ChatLine fromAnn = this.Offered(SystemNoticeKind.DuelInvite, "Ann");
        _duels.Sync(1);

        // Between two frames Ann's invitation is over and Bo's has arrived, with its line.
        this.DuelIs(Invitation() with { OpponentNetworkId = 8UL });
        ChatLine fromBo = this.Offered(SystemNoticeKind.DuelInvite, "Bo");
        _duels.Sync(2);

        fromAnn.HasOpenOffer.Should().BeFalse();
        fromBo.HasOpenOffer.Should().BeTrue();
    }

    [Fact]
    public void TradeRequest_AnsweredOnTheCard_ClosesTheChatLineOfThatSenderOnly()
    {
        PlayerTradeInviteView ann = Request(5UL, "Ann");
        PlayerTradeInviteView bo = Request(6UL, "Bo");
        _session.PlayerTrade.Invites.Returns([ann, bo]);
        ChatLine fromAnn = this.Offered(SystemNoticeKind.TradeInvite, "Ann");
        ChatLine fromBo = this.Offered(SystemNoticeKind.TradeInvite, "Bo");
        _trade.Sync();
        _trade.Sync();
        fromAnn.HasOpenOffer.Should().BeTrue();

        // The session drops the answered request at once.
        _session.PlayerTrade.Invites.Returns([bo]);
        _trade.Sync();

        fromAnn.HasOpenOffer.Should().BeFalse();
        fromBo.HasOpenOffer.Should().BeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PartyInvitation_AnsweredOnItsCard_SendsWhatItsChatButtonsSend(bool accept)
    {
        ChatLine line = this.Offered(SystemNoticeKind.PartyInvite, "Ann");
        line.ExpiresAt = s_later;
        this.ArrangeCards();
        _session.Chat.TryAnswer(line.NoticeId, accept).Returns(true);

        _state.Invitations.Count.Should().Be(1, "a party invitation has a card");
        _party.HandleHudClick(this.Click(this.ButtonOfTheFirstCard(accept)), Width, Height).Should().BeTrue();

        _session.Chat.Received(1).TryAnswer(line.NoticeId, accept);
        line.HasOpenOffer.Should().BeFalse();
    }

    [Fact]
    public void OwnInvitations_HaveOnlyATakeBack_ThatCallsThemOff()
    {
        _session.PlayerTrade.Active.Returns(new PlayerTradeView(
            3U, PlayerTradePhase.Requested, 9UL, "Bo", 0U, default, false, false, false, false, 0L, 0L, [], []));
        this.DuelIs(Invitation() with { Incoming = false });
        _trade.Sync();
        _duels.Sync(1);
        this.ArrangeCards();
        _state.Invitations.Count.Should().Be(2);

        for (int i = 0; i < 2; i++)
        {
            RectangleF card = InvitationLayout.Card((int)this.CanvasWidth(), i);
            DesktopInputFrame click = this.Click(InvitationLayout.Dismiss(in card));
            _ = _duels.HandleHudClick(in click, Width, Height) || _trade.Requests.HandleCard(in click, Width, Height);
        }

        _session.Duels.Received(1).TryForfeit();
        _session.PlayerTrade.Received(1).TryCancel(Arg.Is<PlayerTradeView>(v => v.SessionId == 3U));
    }

    [Fact]
    public void TradeRequest_AnsweredBeforeItsLineWasRead_GivesTheLineNoButtons()
    {
        _session.PlayerTrade.Invites.Returns([Request(5UL, "Ann")]);
        _trade.Sync();
        DateTimeOffset arrived = DateTimeOffset.UtcNow;
        _session.PlayerTrade.Invites.Returns([]);
        _trade.Sync();

        ChatLine late = this.Offered(SystemNoticeKind.TradeInvite, "Ann", arrived);
        ChatLine other = this.Offered(SystemNoticeKind.TradeInvite, "Bo", arrived);

        late.HasOpenOffer.Should().BeFalse();
        other.HasOpenOffer.Should().BeTrue("only that sender's request is settled");
    }

    private static DuelView Invitation() =>
        new(DuelPhase.Invited, true, 7UL, string.Empty, Vector2.Zero, 0f, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddSeconds(20), null);

    private static RemoteEntityView Player(ulong id, string name) =>
        new(id, EntityKind.Player, name, Vector2.Zero, Vector2.Zero, 8f, 50f, 50f);

    private static PlayerTradeInviteView Request(ulong id, string name) =>
        new(id, name, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddSeconds(20));

    private void DuelIs(DuelView? duel) => _session.Duels.Current.Returns(duel);

    private ChatLine Offered(SystemNoticeKind kind, string sender, DateTimeOffset? received = null)
    {
        ChatLine line = new() { Channel = ChatChannel.System, NoticeKind = kind, Args = [sender], NoticeId = ++_notices, ReceivedAt = received };
        _state.Chat.Add(line);
        return line;
    }

    private void ArrangeCards()
    {
        InvitationFeed.Offer(_state, _state.FrameTime, _state.Invitations);
        _state.Invitations.Arrange(InvitationStack.EnterSeconds);
    }

    private RectangleF ButtonOfTheFirstCard(bool accept)
    {
        RectangleF card = InvitationLayout.Card((int)this.CanvasWidth(), 0);
        return accept ? InvitationLayout.Accept(in card) : InvitationLayout.Dismiss(in card);
    }

    private float CanvasWidth()
    {
        _hud.UiScale.Resize(Width, Height);
        return _hud.UiScale.CanvasWidth;
    }

    // The rects are on the UI-scale canvas; the click is in window pixels.
    private DesktopInputFrame Click(RectangleF button)
    {
        _hud.UiScale.Resize(Width, Height);
        float perPixel = _hud.UiScale.ToCanvas(new Vector2(Width, 0f)).X / Width;
        Vector2 centre = new(button.X + (button.Width * 0.5f), button.Y + (button.Height * 0.5f));
        return default(DesktopInputFrame) with { LeftClickPressed = true, MouseScreenPosition = centre / perPixel };
    }
}
