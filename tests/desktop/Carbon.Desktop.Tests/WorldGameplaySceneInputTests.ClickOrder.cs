// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Adventures.Treasure;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Maps.Days;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Desktop.Abstractions.World.Activities;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Activities.Rift;
using Carbon.Desktop.Hud.Activities.Tower;
using Carbon.Desktop.Hud.Activities.Treasure;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Social.Duels;
using Carbon.Desktop.Hud.Social.Invitations;
using Carbon.Desktop.Hud.Social.Party;
using Carbon.Desktop.Hud.Status.Sleep;
using Carbon.Desktop.Hud.Status.Targeting;
using Carbon.Desktop.Input;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Which of two buttons over the world takes a click both would take. Each case brings two of them over one point and
/// clicks it, with both and with the second alone, which shows that the point is the second's too. A run card asks before
/// it leaves and acts on a later press, so a click it takes shows nothing but that the other was not asked.
/// </summary>
public sealed partial class WorldGameplaySceneInputTests
{
    /// <summary>The neighbours in the order the buttons are asked; the first of each takes the click.</summary>
    public enum Pair
    {
        /// <summary>The rift card before the night's sleep.</summary>
        RiftBeforeSleep,
        /// <summary>The night's sleep before the tower card.</summary>
        SleepBeforeTower,
        /// <summary>The tower card before the party frame.</summary>
        TowerBeforeParty,
        /// <summary>The party frame before the guild war.</summary>
        PartyBeforeGuildWar,
        /// <summary>The guild war before the duel.</summary>
        GuildWarBeforeDuel,
        /// <summary>The duel before the trade invitation.</summary>
        DuelBeforeTrade,
        /// <summary>The trade invitation before the targeted player.</summary>
        TradeBeforeTarget,
        /// <summary>The targeted player before the treasure card.</summary>
        TargetBeforeTreasure,
    }

    [Theory]
    [InlineData(Pair.RiftBeforeSleep, "", "sleep")]
    [InlineData(Pair.SleepBeforeTower, "sleep", "")]
    [InlineData(Pair.TowerBeforeParty, "", "party")]
    [InlineData(Pair.PartyBeforeGuildWar, "party", "")]
    [InlineData(Pair.GuildWarBeforeDuel, "", "duel")]
    [InlineData(Pair.DuelBeforeTrade, "", "trade")]
    [InlineData(Pair.TradeBeforeTarget, "", "target")]
    [InlineData(Pair.TargetBeforeTreasure, "", "dig")]
    public void AClickTwoButtonsWouldTake_GoesToTheOneAskedFirst(Pair pair, string both, string secondAlone)
    {
        using (WorldGameplaySceneInputTests rig = new(gpu: true))
        {
            rig.ClickOn(pair, first: true).Should().Be(both, "the first of the two takes the click");
        }

        using (WorldGameplaySceneInputTests rig = new(gpu: true))
        {
            rig.ClickOn(pair, first: false).Should().Be(secondAlone, "the point is the second's too");
        }
    }

    // Sets up the two buttons of the pair over one point, clicks it and says what was asked.
    private string ClickOn(Pair pair, bool first)
    {
        _session.Items.Returns(new Abstractions.Catalogs.SyncedItemCatalog());
        _session.Foods.Returns(new Abstractions.Catalogs.SyncedFoodCatalog());
        _session.Skills.Returns(new Abstractions.Configuration.Synced.SyncedSkillCatalog());
        _session.Monsters.Returns(new Abstractions.Configuration.Synced.SyncedMonsterCatalog());
        _session.Races.Returns(new Abstractions.Configuration.Synced.SyncedRaceCatalog());
        _scene.Settings.Display.ShowMinimap = false;
        this.Frame();

        HudOverlayRenderer hud = _scene.HudRenderer!;
        (Vector2 onCanvas, int canvasWidth) = this.BringTogether(pair, first);
        (int width, int height) = WindowOf(canvasWidth);
        hud.UiScale.Resize(width, height);
        Vector2 point = onCanvas * hud.UiScale.Scale;
        _session.ClearReceivedCalls();
        _session.Parties.ClearReceivedCalls();
        _session.Duels.ClearReceivedCalls();
        _session.GuildWars.ClearReceivedCalls();
        _session.PlayerTrade.ClearReceivedCalls();
        _session.Pose.Sleep.ClearReceivedCalls();
        string toasts = this.ReadHud()["toasts"];
        int digs = _fake.Digs;

        DesktopInputFrame click = default(DesktopInputFrame) with { LeftClickPressed = true, MouseScreenPosition = point };

        _scene.HudButtons!.Handle(in click, width, height).Should().BeTrue("a button lies under the point");
        bool partyAsked = this.ReadHud()["toasts"] != toasts;

        List<string> asked = [];
        Add(asked, "sleep", _session.Pose.Sleep.ReceivedCalls(), "TrySleep");
        if (partyAsked && pair is Pair.TowerBeforeParty or Pair.PartyBeforeGuildWar)
        {
            asked.Add("party");
        }

        Add(asked, "war", _session.GuildWars.ReceivedCalls(), "TrySignUp");
        Add(asked, "duel", _session.Duels.ReceivedCalls(), "TryForfeit");
        Add(asked, "trade", _session.PlayerTrade.ReceivedCalls(), "TryRespond");
        Add(asked, "target", _session.PlayerTrade.ReceivedCalls(), "TryRequest");
        if (_fake.Digs != digs)
        {
            asked.Add("dig");
        }

        return string.Join(' ', asked);
    }

    private static void Add(List<string> asked, string name, IEnumerable<NSubstitute.Core.ICall> calls, string method)
    {
        foreach (NSubstitute.Core.ICall call in calls)
        {
            if (call.GetMethodInfo().Name == method)
            {
                asked.Add(name);
                return;
            }
        }
    }

    private (Vector2 OnCanvas, int CanvasWidth) BringTogether(Pair pair, bool first)
    {
        HudOverlayRenderer hud = _scene.HudRenderer!;
        switch (pair)
        {
            case Pair.RiftBeforeSleep:
                {
                    this.OfferSleep();
                    if (first)
                    {
                        _session.Rift.View.Returns(new RiftView { Phase = RiftPhase.Run });
                    }

                    this.LayOutAt(1280, new Vector2(640f, HudTopStack.TopMargin + 8f));
                    RiftView run = new() { Phase = RiftPhase.Run };
                    RectangleF plate = NightSleepLayout.Plate(1280, 720);
                    RectangleF card = RiftRunCardLayout.Panel(1280, in run, open: true, HudTopStack.TopMargin);
                    RectangleF leave = RiftRunCardLayout.LeaveButton(in card);
                    Vector2 point = Middle(plate, leave.X, leave.Right, plate.Y, plate.Bottom);
                    this.PushCardsTo(point.Y - (Centre(leave).Y - card.Y));
                    return (point, 1280);
                }

            case Pair.SleepBeforeTower:
                {
                    if (first)
                    {
                        this.OfferSleep();
                    }

                    _session.Tower.View.Returns(new TowerView { Phase = TowerPhase.Fighting });
                    this.LayOutAt(1280);
                    RectangleF plate = NightSleepLayout.Plate(1280, 720);
                    RectangleF leave = TowerRunWidget.LeaveButton(1280, 0f);
                    Vector2 point = Middle(plate, leave.X, leave.Right, plate.Y, plate.Bottom);
                    this.PushCardsTo(point.Y - Centre(leave).Y);
                    return (point, 1280);
                }

            case Pair.TowerBeforeParty:
                {
                    this.JoinParty();
                    if (first)
                    {
                        _session.Tower.View.Returns(new TowerView { Phase = TowerPhase.Fighting });
                    }

                    this.LayOutAt(320);
                    RectangleF party = PartyFrameWidget.LeaveRect(hud.Surface.LeftColumn.Party);
                    RectangleF leave = TowerRunWidget.LeaveButton(320, 0f);
                    Vector2 point = new((MathF.Max(party.X, leave.X) + MathF.Min(party.Right, leave.Right)) * 0.5f, Centre(party).Y);
                    this.PushCardsTo(point.Y - Centre(leave).Y);
                    return (point, 320);
                }

            case Pair.PartyBeforeGuildWar:
                {
                    if (first)
                    {
                        this.JoinParty();
                    }

                    _session.GuildWars.Current.Returns(War(GuildWarPhase.Fighting));
                    this.LayOutAt(640);
                    return (Centre(PartyFrameWidget.LeaveRect(new PartyLayout(hud.Surface.LeftColumn.TargetTop, PartyLayout.FullRow))), 640);
                }

            case Pair.GuildWarBeforeDuel:
                {
                    if (first)
                    {
                        _session.GuildWars.Current.Returns(War(GuildWarPhase.SignUp));
                    }

                    this.StartDuel();
                    this.LayOutAt(480);
                    this.PushCardsTo(HudTopStack.TopMargin);
                    RectangleF banner = DuelBannerLayout.Banner(480, HudTopStack.TopMargin);
                    return (Centre(DuelBannerLayout.GiveUp(in banner)), 480);
                }

            case Pair.DuelBeforeTrade:
                {
                    if (first)
                    {
                        this.StartDuel();
                    }

                    this.InviteToTrade(1);
                    this.LayOutAt(560);
                    RectangleF card = InvitationLayout.Card(560, 0);
                    return (Centre(InvitationLayout.Accept(in card)), 560);
                }

            case Pair.TradeBeforeTarget:
                {
                    if (first)
                    {
                        this.InviteToTrade(3);
                    }

                    this.Target(1);
                    this.LayOutAt(272);
                    return (Centre(PlayerTargetWidget.IconRect(0, hud.Surface.LeftColumn.TargetTop)), 272);
                }

            case Pair.TargetBeforeTreasure:
            default:
                {
                    _fake.Treasure = new TreasureView(TreasureEvent.None, 1, 0, 0, 40);
                    if (first)
                    {
                        this.Target(PlayerTargetWidget.MaxTargets);
                    }

                    this.LayOutAt(280);
                    RectangleF dig = TreasureTrackerWidget.DigRect(280, hud.Elements.Column.TreasureTrackerTop(280));
                    return (Centre(dig), 280);
                }
        }
    }

    // A point of the plate that is also between the sides given.
    private static Vector2 Middle(RectangleF plate, float left, float right, float top, float bottom) =>
        new((MathF.Max(plate.X, left) + MathF.Min(plate.Right, right)) * 0.5f, (top + bottom) * 0.5f);

    // A narrow window brings the two sides of the screen together. One too small for the canvas is fitted at a smaller scale.
    private static (int Width, int Height) WindowOf(int canvasWidth) => canvasWidth >= 1280 ? (1280, 720) : (canvasWidth * 3 / 4, 540);

    private void LayOutAt(int canvasWidth, Vector2? cursor = null)
    {
        this.Frame(); // the windows are fed from the session
        (int width, int height) = WindowOf(canvasWidth);
        _scene.HudRenderer!.Stepper.Update(_fake, width, height, 1f, cursor);
    }

    // Moves the run cards' place down or back up, as cards above them would.
    private void PushCardsTo(float top)
    {
        HudTopStack stack = _scene.HudRenderer!.Surface.TopStack;
        TopCards cards = new() { Instance = new TopCard(10f, 10f) };
        if (top > HudTopStack.TopMargin)
        {
            cards = cards with { Connection = new TopCard(10f, top - HudTopStack.ConnectionTop - 6f) };
        }

        stack.Arrange(in cards, sideReach: 1000f, viewportHeight: 720, frameDt: 0f);
    }

    private void OfferSleep() => _session.Pose.Sleep.Night.Returns(new NightSleepView(1U, NightSleepState.Offered));

    private void JoinParty() =>
        _session.Parties.Current.Returns(new PartyView([new PartyMemberView("An", true), new PartyMemberView("Binh", true)], 1, 0));

    private static GuildWarView War(GuildWarPhase phase) => new(
        phase, default, "Wolves", "WLF", false, false, default, 0, 0, 0, 0, default, default, default, 0,
        DateTimeOffset.MaxValue, null, DateTimeOffset.MaxValue);

    private void StartDuel() =>
        _session.Duels.Current.Returns(new DuelView(DuelPhase.Fighting, false, 77UL, "Bo", Vector2.Zero, 200f, default, DateTimeOffset.MaxValue, null));

    private void InviteToTrade(int count)
    {
        List<PlayerTradeInviteView> invites = [];
        for (int i = 0; i < count; i++)
        {
            invites.Add(new PlayerTradeInviteView(77UL + (ulong)i, "Bo", DateTimeOffset.UnixEpoch.AddSeconds(i), DateTimeOffset.MaxValue));
        }

        _session.PlayerTrade.Invites.Returns(invites);
    }

    private void Target(int count)
    {
        List<RemoteEntityView> others = [];
        for (int i = 0; i < count; i++)
        {
            others.Add(Other(EntityId + (ulong)i, _player + new Vector2(3000f, 0f)));
        }

        this.Remotes([.. others]);
        for (int i = count - 1; i >= 0; i--)
        {
            this.Hud.FocusPlayerTarget(EntityId + (ulong)i);
        }
    }
}
