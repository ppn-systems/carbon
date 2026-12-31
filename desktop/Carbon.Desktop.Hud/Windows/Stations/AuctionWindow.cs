// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Items.Auctions;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Economy.Auction;
using Carbon.Desktop.Hud.Economy.Auction.Browsing;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Windowing.Input;
using Carbon.Maps.Building;
using Carbon.Progression.Actors;

namespace Carbon.Desktop.Hud.Windows.Stations;

/// <summary>The auction house window (ADR-086).</summary>
public sealed class AuctionWindow : HudServerWindow<AuctionContents>
{
    private readonly HudSurface _surface;
    private readonly AuctionTooltip _tooltip = new();
    private readonly AuctionModalWidget _widget;

    private const float CloseSlackPx = 16f;

    private readonly ToastFeedWidget _toasts;
    private readonly AuctionClicks _clicks;

    internal AuctionWindow(HudSurface surface, ToastFeedWidget toasts, TimeProvider time)
    {
        _surface = surface;
        _widget = new AuctionModalWidget(surface);
        _toasts = toasts;
        _clicks = new AuctionClicks(this, toasts, time);
    }

    /// <summary>Gets the window's own state.</summary>
    public AuctionViewState View { get; } = new();

    /// <inheritdoc/>
    public override bool IsCapturingText => this.IsOpen && this.View.IsCapturingText;

    internal override int FocusPage => ((int)this.View.Tab * 4) + (int)this.View.Open;

    internal override bool TakesText => this.View.Open != AuctionFilter.None || base.TakesText;

    internal override bool TryEscapeBeforeDetails()
    {
        if (this.View.Open == AuctionFilter.None)
        {
            return false;
        }

        this.View.Open = AuctionFilter.None;
        this.View.Touch();
        return true;
    }

    // A text box takes its letters; an open list takes the arrows.
    internal override void PressTextKey(EditingKeyPress press)
    {
        if (this.View.Open == AuctionFilter.None)
        {
            base.PressTextKey(press);
            return;
        }

        int step = press.Key == EditingKey.Left ? -1 : press.Key == EditingKey.Right ? 1 : 0;
        int count = AuctionFilterChoices.Count(this.View.Open);
        this.View.Highlight = (this.View.Highlight + step + count) % count;
        this.View.Touch();
    }

    internal override void Follow(IWorldSession session, float dt)
    {
        _clicks.Follow(session);
        if (session.Auction.TryTakeReply(out AuctionReply reply))
        {
            _toasts.Push(AuctionText.Reply(reply), reply.Result == AuctionResultCode.Ok ? NoticeTone.Info : NoticeTone.Warning);
            this.View.Done.Answer(reply);
            this.View.Touch();
        }
    }

    internal override AuctionContents? Active(IWorldSession session) => session.Auction.Active;

    internal override void Dismiss(IWorldSession session) => session.Auction.Close();

    // Any auctioneer near enough will do; the slack keeps the window from closing at the edge of the reach that opens it.
    internal override bool IsInReach(IWorldSession session, AuctionContents view)
    {
        Vector2 me = session.LocalPlayerInterpolatedPosition;
        IReadOnlyList<RemoteEntityView> remotes = session.RemoteEntities;
        float reach = InteractionReach.TalkPx + CloseSlackPx;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView entity = remotes[i];
            if (entity.Kind == EntityKind.Npc && (session.GetNpcCapabilities(entity.ArchetypeId) & NpcCapabilities.Auction) != 0 &&
                session.ChunkWorld.Hand.ReachesPoint(me, entity.Position, reach))
            {
                return true;
            }
        }

        return false;
    }

    internal override void Showing(AuctionContents? next, bool wasShown)
    {
        if (next is not null && !wasShown)
        {
            this.View.Reset();
        }
        else if (next is null && wasShown)
        {
            // The boxes let go of the keyboard at once; the rest stays for the closing animation.
            this.View.Name.IsFocused = false;
            this.View.Price.IsFocused = false;
        }
    }

    internal override void HandleInput(IWorldSession session, in HudWindowInput input)
    {
        if (this.Content is AuctionContents contents)
        {
            _clicks.Follow(session);
            _clicks.Handle(contents, in input);
        }
    }

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        f.DrawScrim(UiPalette.Scrim.A);
        if (this.Displayed is AuctionContents auction)
        {
            _widget.Render(in f, auction, this.View, state.PointerDown);
            AuctionLayout layout = AuctionLayout.For(f.ViewportWidth, f.ViewportHeight);
            if (this.View.Open == AuctionFilter.None)
            {
                _tooltip.Render(in f, auction, this.View);
            }

            AuctionFilterList.Render(in f, in layout, this.View);
        }
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => AuctionLayout.For(width, height).Close.Contains(mouse);

    internal override bool Contains(Vector2 mouse, int width, int height) => AuctionLayout.For(width, height).Window.Contains(mouse);

    internal override TextFieldBuffer? TextField =>
        this.View.Name.IsFocused ? this.View.Name : this.View.Price;

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        if (this.Content is not AuctionContents contents)
        {
            return;
        }

        AuctionLayout layout = AuctionLayout.For(width, height);
        AuctionFocus.Collect(targets, world, world, contents, this.View, in layout);
    }
}
