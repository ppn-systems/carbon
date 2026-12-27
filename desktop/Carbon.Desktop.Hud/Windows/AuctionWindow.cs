// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Items.Catalog;
using Carbon.Desktop.Abstractions.Session;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Hud.Auction;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Ui.Skin;
using Carbon.Items.Containers;
using Carbon.Maps.Building;
using Carbon.Progression.Actors;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The auction house window (ADR-086).</summary>
public sealed class AuctionWindow : HudServerWindow<AuctionContents>
{
    private readonly HudSurface _surface;
    private readonly AuctionTooltip _tooltip = new();
    private readonly AuctionModalWidget _widget = new();

    private const float CloseSlackPx = 16f;

    private readonly ToastFeedWidget _toasts;
    private readonly AuctionClicks _clicks;

    internal AuctionWindow(HudSurface surface, ToastFeedWidget toasts, TimeProvider time)
    {
        _surface = surface;
        _toasts = toasts;
        _clicks = new AuctionClicks(this, toasts, time);
    }

    /// <summary>Gets the window's own state.</summary>
    public AuctionViewState View { get; } = new();

    /// <inheritdoc/>
    public override bool IsCapturingText => this.IsOpen && this.View.IsCapturingText;

    internal override int FocusPage => (int)this.View.Tab;

    internal override void Follow(IWorldSession session, float dt)
    {
        _clicks.Follow(session);
        if (session.Auction.TryTakeReply(out AuctionReply reply))
        {
            _toasts.Push(AuctionText.Reply(reply), reply.Result == AuctionResultCode.Ok ? NoticeTone.Info : NoticeTone.Warning);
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
            _tooltip.Render(in f, auction, this.View.Tab);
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
        for (int i = 0; i < AuctionLayout.TabCount; i++)
        {
            targets.Add(UiTabStrip.TabRect(layout.Tabs, i, AuctionLayout.TabCount));
        }

        switch (this.View.Tab)
        {
            case AuctionTab.Search:
                targets.Add(layout.Name);
                targets.Add(layout.Category);
                targets.Add(layout.Tier);
                targets.Add(layout.Sort);
                for (int i = 0; i < contents.Found.Count && i < AuctionLimits.PageSize; i++)
                {
                    if (!contents.Found[i].Own)
                    {
                        targets.Add(layout.Buy(i));
                    }
                }

                targets.Add(UiPager.PreviousRect(layout.Pager));
                targets.Add(UiPager.NextRect(layout.Pager));
                break;
            case AuctionTab.Mine:
                for (int i = 0; i < contents.Mine.Count && i < AuctionLayout.MineRows; i++)
                {
                    targets.Add(layout.Cancel(i));
                }

                // A click on a bag slot only chooses what to sell, so the slots take focus.
                Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
                world.CopyInventorySlots(bag);
                for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
                {
                    if (!bag[i].IsEmpty)
                    {
                        targets.Add(layout.Bag.SlotRect(i));
                    }
                }

                targets.Add(layout.Price);
                targets.Add(layout.Sell);
                break;
            case AuctionTab.Claims:
            default:
                for (int i = 0; i < contents.Claims.Count && i < AuctionLimits.MaxClaimsShown; i++)
                {
                    targets.Add(layout.Claim(i));
                }

                break;
        }

        targets.Add(layout.Close);
    }
}
