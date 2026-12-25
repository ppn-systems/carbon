// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Items.Catalog;
using Carbon.Desktop.Abstractions.Session;
using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Hud.Auction;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Ui.Skin;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The auction house window (ADR-086).</summary>
public sealed class AuctionWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly AuctionTooltip _tooltip = new();
    private readonly AuctionModalWidget _widget = new();

    internal AuctionWindow(HudSurface surface) => _surface = surface;

    internal override HudModalKind Kind => HudModalKind.Auction;

    internal override int FocusPage => (int)_surface.State.AuctionView.Tab;

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        f.DrawScrim(UiPalette.Scrim.A);
        if (state.DisplayedAuction is AuctionContents auction)
        {
            _widget.Render(in f, auction, state.AuctionView, state.PointerDown);
            _tooltip.Render(in f, auction, state.AuctionView.Tab);
        }
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => AuctionLayout.For(width, height).Close.Contains(mouse);

    internal override bool Contains(Vector2 mouse, int width, int height) => AuctionLayout.For(width, height).Window.Contains(mouse);

    internal override TextFieldBuffer? TextField =>
        _surface.State.AuctionView.Name.IsFocused ? _surface.State.AuctionView.Name : _surface.State.AuctionView.Price;

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        if (_surface.State.Auction is not AuctionContents contents)
        {
            return;
        }

        AuctionLayout layout = AuctionLayout.For(width, height);
        for (int i = 0; i < AuctionLayout.TabCount; i++)
        {
            targets.Add(UiTabStrip.TabRect(layout.Tabs, i, AuctionLayout.TabCount));
        }

        switch (_surface.State.AuctionView.Tab)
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
