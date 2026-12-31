// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Notices.S2C;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Gameplay.GuildWars;
using Carbon.Desktop.Gameplay.Parties;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Social.GuildWars;
using Carbon.Desktop.Hud.Social.Party;
using Carbon.Desktop.Hud.Social.Tabs;
using Carbon.Desktop.Input;
using Carbon.Desktop.Networking.Social;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;
using GuildWarChangedEvent = Carbon.Contracts.Social.GuildWars.S2C.GuildWarChangedEvent;

namespace Carbon.Desktop.Tests;

/// <summary>Offers are listed, stay marked while open and close when they expire, are answered or are settled elsewhere.</summary>
public sealed class OfferClosingTests
{
    [Theory]
    [InlineData(SystemNoticeKind.FriendInvite)]
    [InlineData(SystemNoticeKind.PartyInvite)]
    [InlineData(SystemNoticeKind.GuildWarChallenge)]
    [InlineData(SystemNoticeKind.DuelInvite)]
    public void Offer_ClosesWhenItsLifetimeEnds(SystemNoticeKind kind)
    {
        ManualClock clock = new();
        ChatPanelState chat = new(clock);
        ChatLine offer = Offer(kind);
        chat.Add(offer);

        clock.Now = clock.Now.AddSeconds(OfferLifetimes.SecondsOf(kind) - 0.5);
        chat.Step(0.016f, hovered: false);
        chat.Offers.HasOpen.Should().BeTrue();

        int revision = chat.Offers.Revision;
        clock.Now = clock.Now.AddSeconds(1);
        chat.Step(0.016f, hovered: false);

        offer.HasOpenOffer.Should().BeFalse();
        chat.Offers.HasOpen.Should().BeFalse();
        chat.Offers.Revision.Should().BeGreaterThan(revision, "the buttons are rebuilt away");
    }

    [Theory]
    [InlineData(59, true)]
    [InlineData(61, false)]
    public void Offer_ReadLate_CountsItsLifeFromItsArrival(int secondsUnread, bool open)
    {
        ManualClock clock = new();
        ChatPanelState chat = new(clock);
        ChatLine offer = Offer(SystemNoticeKind.PartyInvite, clock.Now);
        OfferLifetimes.SecondsOf(SystemNoticeKind.PartyInvite).Should().Be(60);

        clock.Now = clock.Now.AddSeconds(secondsUnread);
        chat.Add(offer);

        offer.HasOpenOffer.Should().Be(open);
    }

    [Fact]
    public void Offer_SettledBeforeItWasRead_HasNoButtonsAndALaterOneHas()
    {
        ManualClock clock = new();
        ChatPanelState chat = new(clock);
        ChatLine settled = Offer(SystemNoticeKind.GuildWarChallenge, clock.Now);
        clock.Now = clock.Now.AddSeconds(2);
        chat.Offers.CloseAll(SystemNoticeKind.GuildWarChallenge);

        chat.Add(settled);
        clock.Now = clock.Now.AddSeconds(2);
        ChatLine next = Offer(SystemNoticeKind.GuildWarChallenge, clock.Now);
        chat.Add(next);

        settled.HasOpenOffer.Should().BeFalse();
        next.HasOpenOffer.Should().BeTrue();
    }

    [Fact]
    public void Notice_IsStampedWhenItArrives()
    {
        ChatSession session = new(Outbox.Offline);
        using SystemNoticeEvent notice = new() { Kind = SystemNoticeKind.PartyInvite, NoticeId = 4U, Args = ["Bo"] };
        DateTimeOffset before = DateTimeOffset.UtcNow;

        session.OnSystemNoticeEvent(notice);
        List<ChatLine> lines = [];
        session.DrainIncoming(lines);

        lines.Should().ContainSingle().Which.ReceivedAt.Should().BeOnOrAfter(before).And.BeOnOrBefore(DateTimeOffset.UtcNow);
    }

    [Fact]
    public void Invitations_ListPartyAndWarOffersWithTheOthers_NewestFirst()
    {
        ChatPanelState chat = new();
        foreach (SystemNoticeKind kind in new[] { SystemNoticeKind.FriendInvite, SystemNoticeKind.TradeInvite, SystemNoticeKind.PartyInvite, SystemNoticeKind.GuildWarChallenge, SystemNoticeKind.GuildWarSignUp })
        {
            chat.Add(Offer(kind));
        }

        List<ChatLine> listed = [];
        _ = new SocialInvitesTab().CollectOpenOffers(chat.Log, listed);

        listed.ConvertAll(static l => l.NoticeKind).Should().Equal(
            SystemNoticeKind.GuildWarSignUp, SystemNoticeKind.GuildWarChallenge, SystemNoticeKind.PartyInvite, SystemNoticeKind.FriendInvite);
    }

    [Fact]
    public void WarChallenge_AnsweredByAnyOfficer_ClosesTheChatLine()
    {
        using Rig rig = new();
        rig.War(GuildWarPhase.Challenged, incoming: true);
        ChatLine offer = Offer(SystemNoticeKind.GuildWarChallenge);
        rig.State.Chat.Add(offer);
        rig.Wars.Sync(1);
        offer.HasOpenOffer.Should().BeTrue();

        rig.War(GuildWarPhase.SignUp, incoming: true);
        rig.Wars.Sync(2);

        offer.HasOpenOffer.Should().BeFalse();
    }

    [Fact]
    public void PartyInvitation_ClosesOnceThePlayerIsInAParty()
    {
        using Rig rig = new();
        ChatLine offer = Offer(SystemNoticeKind.PartyInvite);
        rig.State.Chat.Add(offer);
        rig.Party.Sync(1);
        offer.HasOpenOffer.Should().BeTrue();

        rig.Session.Parties.Current.Returns(new PartyView([], 0, 0));
        rig.Party.Sync(2);

        offer.HasOpenOffer.Should().BeFalse();
    }

    [Fact]
    public void PartyFrameButtons_AskOnce_AndActOnTheSecondClickInTime()
    {
        using Rig rig = new();
        rig.State.Party = new PartyView([new PartyMemberView("An", true), new PartyMemberView("Binh", true)], 0, 0);
        RectangleF kick = PartyFrameWidget.KickRect(1, rig.Hud.Surface.LeftColumn.Party);
        DesktopInputFrame click = Click(new Vector2(kick.X + 4f, kick.Y + 4f));

        rig.Party.HandleHudClick(in click, 1280, 720).Should().BeTrue();
        rig.Clock.Now += PartyInteraction.ConfirmWindow;
        _ = rig.Party.HandleHudClick(in click, 1280, 720);
        _ = rig.Party.HandleHudClick(in click, 1280, 720);
        rig.Session.Parties.ReceivedCalls().Should().NotContain(static c => c.GetMethodInfo().Name.StartsWith("Try", StringComparison.Ordinal));

        rig.Clock.Now += TimeSpan.FromSeconds(0.5);
        _ = rig.Party.HandleHudClick(in click, 1280, 720);

        _ = rig.Session.Parties.Received(1).TryKick("Binh");
    }

    [Fact]
    public void PartyFrameButtons_DoubleClick_AsksOnce_AndAnotherButtonAsksAtOnce()
    {
        using Rig rig = new();
        rig.State.Party = new PartyView([new PartyMemberView("An", true), new PartyMemberView("Binh", true)], 0, 0);
        RectangleF kick = PartyFrameWidget.KickRect(1, rig.Hud.Surface.LeftColumn.Party);
        DesktopInputFrame click = Click(new Vector2(kick.X + 4f, kick.Y + 4f));
        RectangleF promote = PartyFrameWidget.PromoteRect(1, rig.Hud.Surface.LeftColumn.Party);
        DesktopInputFrame other = Click(new Vector2(promote.X + 4f, promote.Y + 4f));

        _ = rig.Party.HandleHudClick(in click, 1280, 720);
        string asked = rig.Hud.Toasts.DisplayText(0);
        rig.Clock.Now += TimeSpan.FromSeconds(0.1);
        _ = rig.Party.HandleHudClick(in click, 1280, 720);

        rig.Hud.Toasts.Count.Should().Be(1);
        rig.Hud.Toasts.DisplayText(0).Should().Be(asked, "one question, not one counted twice");

        _ = rig.Party.HandleHudClick(in other, 1280, 720);

        rig.Hud.Toasts.Count.Should().Be(2);
        rig.Session.Parties.ReceivedCalls().Should().NotContain(static c => c.GetMethodInfo().Name.StartsWith("Try", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(GuildRank.Member, false)]
    [InlineData(GuildRank.Officer, true)]
    [InlineData(GuildRank.Leader, true)]
    public void WarAnswerButtons_AskTheirOwnFlag_WhichTheWarRightSets(GuildRank rank, bool answers)
    {
        using Rig rig = new();
        ISocialSession social = Substitute.For<ISocialSession>();
        _ = social.Snapshot.Returns(SocialSnapshot.Empty with { GuildName = "Knights", MyRank = rank });
        rig.Hud.SocialWindow.Update(social, "An", 0.1f);
        rig.War(GuildWarPhase.Challenged, incoming: true);
        rig.Wars.Sync(1);
        rig.State.CanAnswerGuildWar.Should().Be(answers);
        rig.State.Chat.CanInviteToGuild = !answers;
        RectangleF accept = GuildWarWidget.ButtonRect(1280, rig.State.GuildWar!);
        DesktopInputFrame click = Click(new Vector2(accept.X + 4f, accept.Y + 4f));

        rig.Wars.HandleHudClick(in click, 1280, 720).Should().BeTrue();

        _ = rig.Session.GuildWars.Received(answers ? 1 : 0).TryAccept();
    }

    private static DesktopInputFrame Click(Vector2 mouse) => new(
        MoveDirection: Vector2.Zero,
        Sprint: false,
        ZoomMultiplier: null,
        JumpPressed: false,
        LeftClickPressed: true,
        LeftMouseDown: true,
        RightClickPressed: false,
        RightMouseDown: false,
        ShiftHeld: false,
        ScrollSlotDelta: 0,
        MouseScreenPosition: mouse,
        NumberSlotPressed: null,
        SkillSlotPressed: null,
        ToggleInventoryPressed: false,
        CycleTargetPressed: false,
        InteractOrPickupPressed: false,
        DropItemPressed: false,
        ToggleCraftPressed: false,
        ToggleForgePressed: false,
        ToggleMinimapPressed: false,
        ToggleRestPressed: false,
        ToggleHudPressed: false,
        HarvestPressed: false,
        ToggleDoorPressed: false,
        DemolishStructurePressed: false,
        ToggleDebugPressed: false,
        ScreenshotPressed: false,
        EscapePressed: false);

    private static ChatLine Offer(SystemNoticeKind kind, DateTimeOffset? received = null) =>
        new() { ReceivedAt = received, Channel = ChatChannel.System, NoticeKind = kind, Args = ["Ann", "Wolves"], NoticeId = (uint)kind };

    private sealed class Rig : IDisposable
    {
        private readonly HudOverlayRenderer _hud;

        public Rig()
        {
            _hud = new HudOverlayRenderer(this.Session, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), this.State);
            this.Wars = new GuildWarInteraction(this.Session, this.Session.GuildWars, _hud, new AutomationOptions());
            this.Party = new PartyInteraction(this.Session, this.Session.Parties, this.Session.Chat, _hud, new AutomationOptions(), this.Clock);
        }

        public ManualClock Clock { get; } = new();

        public HudOverlayRenderer Hud => _hud;

        public HudUiState State { get; } = new();

        public IWorldSession Session { get; } = QuietWorld.For<IWorldSession>();

        public GuildWarInteraction Wars { get; }

        public PartyInteraction Party { get; }

        public void War(GuildWarPhase phase, bool incoming)
        {
            GuildWarSession wars = new(Outbox.Offline);
            using GuildWarChangedEvent status = new() { Phase = phase, Incoming = incoming };
            wars.OnStatus(status);
            this.Session.GuildWars.Current.Returns(wars.Current);
        }

        public void Dispose() => _hud.Dispose();
    }
}
