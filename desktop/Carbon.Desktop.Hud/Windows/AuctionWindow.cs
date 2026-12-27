// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Windowing.Input;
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
        float reach = StationReach.NpcPx + CloseSlackPx;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView entity = remotes[i];
            if (entity.Kind == EntityKind.Npc && (session.GetNpcCapabilities(entity.ArchetypeId) & NpcCapabilities.Auction) != 0 &&
                Vector2.DistanceSquared(me, entity.Position) <= reach * reach)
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
        if (this.View.Open != AuctionFilter.None)
        {
            for (int i = 0; i < AuctionFilterChoices.Count(this.View.Open); i++)
            {
                targets.Add(layout.Option(this.View.Open, i));
            }

            return;
        }

        for (int i = 0; i < AuctionLayout.TabCount; i++)
        {
            targets.Add(UiTabStrip.TabRect(layout.Tabs, i, AuctionLayout.TabCount));
        }

        switch (this.View.Tab)
        {
            case AuctionTab.Search:
                this.CollectSearch(targets, world, contents, in layout);
                break;
            case AuctionTab.Mine:
                this.CollectMine(targets, world, contents, in layout);
                break;
            case AuctionTab.Claims:
            default:
                for (int i = 0; i < AuctionLayout.ClaimsInView && (this.View.ClaimRows.First * 2) + i < contents.Claims.Count; i++)
                {
                    targets.Add(layout.ClaimButton(i));
                }

                break;
        }

        targets.Add(layout.Close);
    }

    // Only what is drawn and can be pressed: no Buy without gold for it, no pager for one page.
    private void CollectSearch(HudFocusTargets targets, IWorldSession world, AuctionContents contents, in AuctionLayout layout)
    {
        targets.Add(layout.Name);
        targets.Add(layout.Category);
        targets.Add(layout.Tier);
        targets.Add(layout.Sort);
        for (int i = 0; i < contents.Found.Count && i < AuctionLimits.PageSize; i++)
        {
            targets.Add(layout.Found(i));
        }

        if (!this.View.Done.Shown && AuctionPick.Found(contents, this.View) is { Own: false } found && found.Gold <= world.LocalPlayerGold)
        {
            targets.Add(layout.PaneButton);
        }

        if (contents.Total > AuctionLimits.PageSize)
        {
            targets.Add(UiPager.PreviousRect(layout.Pager));
            targets.Add(UiPager.NextRect(layout.Pager));
        }
    }

    // A press on a bag slot only chooses what to sell, so the slots that hold something take focus.
    private void CollectMine(HudFocusTargets targets, IWorldSession world, AuctionContents contents, in AuctionLayout layout)
    {
        for (int i = 0; i < contents.Mine.Count && i < AuctionLayout.MineRows; i++)
        {
            targets.Add(layout.Mine(i));
        }

        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(bag);
        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
        {
            if (!bag[i].IsEmpty)
            {
                targets.Add(layout.Bag.SlotRect(i));
            }
        }

        bool own = AuctionPick.Own(contents, this.View) is not null;
        if (!own)
        {
            targets.Add(layout.Price);
        }

        ItemSlot picked = AuctionSalePanel.Chosen(this.View, bag);
        if (own || AuctionSale.Check(in picked, this.View.Price.Text, contents.Terms) == AuctionSaleState.Ready)
        {
            targets.Add(layout.PaneButton);
        }
    }
}
