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
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The auction house window (ADR-086).</summary>
public sealed class AuctionWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly AuctionTooltip _tooltip = new();

    internal AuctionWindow(HudSurface surface) => _surface = surface;

    internal override HudModalKind Kind => HudModalKind.Auction;

    internal override int FocusPage => (int)_surface.State.AuctionView.Tab;

    internal override void Render(in HudWindowFrame f)
    {
        HudUiState state = _surface.State;
        f.DrawScrim(138);
        if (state.DisplayedAuction is AuctionContents auction)
        {
            AuctionModalWidget.Render(f.SpriteBatch, f.Geometry, f.Skin, f.Fonts, f.Art, f.ScreenProj, f.World, auction, state.AuctionView, f.World.LocalPlayerGold, f.ViewportWidth, f.ViewportHeight, f.Mouse, state.PointerDown, f.AnimTime, f.Quality);
            _tooltip.Render(in f, auction, state.AuctionView.Tab, f.Mouse);
        }
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height)
    {
        (float ox, float oy) = AuctionLayout.Origin(width, height);
        return AuctionLayout.CloseRect(ox, oy).Contains(mouse);
    }

    internal override bool Contains(Vector2 mouse, int width, int height) => AuctionLayout.Contains(mouse, width, height);

    internal override TextFieldBuffer? TextField =>
        _surface.State.AuctionView.Name.IsFocused ? _surface.State.AuctionView.Name : _surface.State.AuctionView.Price;

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        if (_surface.State.Auction is not AuctionContents contents)
        {
            return;
        }

        (float ox, float oy) = AuctionLayout.Origin(width, height);
        for (int i = 0; i <= (int)AuctionTab.Claims; i++)
        {
            targets.Add(AuctionLayout.TabRect(ox, oy, i));
        }

        switch (_surface.State.AuctionView.Tab)
        {
            case AuctionTab.Search:
                targets.Add(AuctionLayout.NameRect(ox, oy));
                targets.Add(AuctionLayout.CategoryRect(ox, oy));
                targets.Add(AuctionLayout.TierRect(ox, oy));
                targets.Add(AuctionLayout.SortRect(ox, oy));
                for (int i = 0; i < contents.Found.Count && i < AuctionLimits.PageSize; i++)
                {
                    if (!contents.Found[i].Own)
                    {
                        targets.Add(AuctionLayout.BuyRect(ox, oy, i));
                    }
                }

                targets.Add(AuctionLayout.PreviousRect(ox, oy));
                targets.Add(AuctionLayout.NextRect(ox, oy));
                break;
            case AuctionTab.Mine:
                for (int i = 0; i < contents.Mine.Count && i < AuctionLayout.MineRows; i++)
                {
                    targets.Add(AuctionLayout.CancelRect(ox, oy, i));
                }

                // A click on a bag slot only chooses what to sell, so the slots take focus.
                Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
                world.CopyInventorySlots(bag);
                for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
                {
                    if (!bag[i].IsEmpty)
                    {
                        targets.Add(AuctionLayout.BagRect(ox, oy, i));
                    }
                }

                targets.Add(AuctionLayout.PriceRect(ox, oy));
                targets.Add(AuctionLayout.SellRect(ox, oy));
                break;
            case AuctionTab.Claims:
            default:
                for (int i = 0; i < contents.Claims.Count && i < AuctionLimits.MaxClaimsShown; i++)
                {
                    targets.Add(AuctionLayout.ClaimButton(ox, oy, i));
                }

                break;
        }

        targets.Add(AuctionLayout.CloseRect(ox, oy));
    }
}
