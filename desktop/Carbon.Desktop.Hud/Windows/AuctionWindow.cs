// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Controls;
using Carbon.Items.Catalog;
using Carbon.Desktop.Abstractions.Session;
using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Auction;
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

    /// <summary>Gets the window's own state.</summary>
    public AuctionViewState View { get; } = new();

    /// <inheritdoc/>
    public override bool IsCapturingText => this.IsOpen && this.View.IsCapturingText;

    private AuctionContents? _view;

    /// <summary>Gets what the open window shows, or <see langword="null"/> while it is closed.</summary>
    public AuctionContents? Auction => this.IsOpen ? _view : null;

    /// <summary>Gets what the window draws: kept after it closed until its closing animation is over.</summary>
    public AuctionContents? Displayed => _view;

    /// <summary>Shows <paramref name="view"/> in the window, opening it, or closes it for <see langword="null"/>.</summary>
    public void Show(AuctionContents? view)
    {
        if (view is null)
        {
            this.Registry.Close(this);
            return;
        }

        _view = view;
        this.Registry.Open(this);
    }

    internal override void OnFadeEnded() => _view = null;

    internal override int FocusPage => (int)this.View.Tab;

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
        if (this.Auction is not AuctionContents contents)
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
