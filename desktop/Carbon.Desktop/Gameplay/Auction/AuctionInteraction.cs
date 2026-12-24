// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Auction;
using Carbon.Desktop.Input;
using Carbon.Economy.Auction;
using Carbon.Economy.Config;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building;
using Carbon.Progression.Actors;

namespace Carbon.Desktop.Gameplay.Auction;

/// <summary>
/// Scene-side controller of the auction window (ADR-086), like the guild vault's: mirrors what the server pushed into the
/// HUD, closes on another window or on walking away, and turns clicks and typing into requests.
/// </summary>
internal sealed class AuctionInteraction(IWorldSession session, HudOverlayRenderer hud, TimeProvider? time = null)
{
    private const float CloseSlackPx = 16f;
    private const byte HighestTier = 6;

    private readonly IWorldSession _session = session ?? throw new ArgumentNullException(nameof(session));
    private readonly HudOverlayRenderer _hud = hud ?? throw new ArgumentNullException(nameof(hud));
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly AskFirst<(AuctionTarget Action, ulong Id, long Gold, int Slot, int Quantity)> _ask = new();
    private bool _shown;

    private AuctionViewState View => _hud.State.AuctionView;

    /// <summary>Once per frame: shows what the server pushed, or closes.</summary>
    public void Sync()
    {
        IAuctionSession auction = _session.Auction;
        if (auction.TryTakeReply(out AuctionReply reply))
        {
            _hud.PushNotification(AuctionText.Reply(reply), reply.Result == AuctionResultCode.Ok ? NoticeTone.Info : NoticeTone.Warning);
        }

        AuctionContents? active = auction.Active;
        if (active is not null &&
            ((_shown && _hud.State.Auction is null) ||
             _hud.State.ShowPlayerModal ||
             _hud.State.ShowForgeModal ||
             _hud.State.Trader is not null ||
             _hud.State.Repair.IsOpen ||
             _hud.State.Furnace is not null ||
             _hud.State.Chest is not null ||
             !this.IsNear()))
        {
            auction.Close();
            active = null;
        }

        if (active is not null && !_shown)
        {
            this.View.Reset();
        }
        else if (active is null && _shown)
        {
            // The boxes let go of the keyboard at once; the rest stays for the closing animation.
            this.View.Name.IsFocused = false;
            this.View.Price.IsFocused = false;
        }

        _hud.State.Auction = active;
        _shown = active is not null;
    }

    /// <summary>Types one character into the box that has the keyboard.</summary>
    /// <param name="ch">The character.</param>
    public void TypeChar(char ch)
    {
        if (this.View.Name.IsFocused)
        {
            if (this.View.Name.AppendChar(ch))
            {
                this.SearchFromFirstPage();
            }
        }
        else if (char.IsAsciiDigit(ch) && this.View.Price.AppendChar(ch))
        {
            this.Reprice();
        }
    }

    /// <summary>Deletes one character from the box that has the keyboard.</summary>
    public void Backspace()
    {
        if (this.View.Name.Backspace())
        {
            this.SearchFromFirstPage();
        }
        else if (this.View.Price.Backspace())
        {
            this.Reprice();
        }
    }

    /// <summary>Handles the mouse and the wheel for the open window once per frame.</summary>
    /// <param name="input">This frame's input.</param>
    /// <param name="width">Viewport width.</param>
    /// <param name="height">Viewport height.</param>
    /// <param name="dt">Frame seconds, for the caret.</param>
    public void HandleWindowInput(in DesktopInputFrame input, int width, int height, float dt)
    {
        if (_hud.State.Auction is not AuctionContents contents)
        {
            return;
        }

        this.View.Name.Step(dt);
        this.View.Price.Step(dt);
        if (this.View.Tab == AuctionTab.Search && input.ScrollSlotDelta != 0)
        {
            this.Turn(contents, Math.Sign(input.ScrollSlotDelta));
        }

        if (!input.LeftClickPressed)
        {
            return;
        }

        Vector2 mouse = input.MouseScreenPosition;
        AuctionTarget target = AuctionLayout.HitTest(mouse, width, height, this.View.Tab, out int index);
        if (target == AuctionTarget.Close || !AuctionLayout.Contains(mouse, width, height))
        {
            _hud.State.Auction = null;
            return;
        }

        this.Press(contents, target, index);
    }

    private void Press(AuctionContents contents, AuctionTarget target, int index)
    {
        ulong confirmingBuy = this.View.ConfirmBuy;
        bool confirmingSell = this.View.ConfirmSell;
        ulong confirmingCancel = this.View.ConfirmCancel;
        if (confirmingBuy == 0UL && !confirmingSell && confirmingCancel == 0UL)
        {
            // The window dropped its question (another click, a new price): the next one starts over.
            _ask.Reset();
        }

        this.View.ConfirmCancel = 0UL;
        this.View.ConfirmBuy = 0UL;
        this.View.ConfirmSell = false;
        this.View.Name.IsFocused = target == AuctionTarget.Name;
        this.View.Price.IsFocused = target == AuctionTarget.Price;

        switch (target)
        {
            case AuctionTarget.Tab:
                this.View.Tab = (AuctionTab)index;
                break;
            case AuctionTarget.Category:
                this.View.Category = this.View.Category == AuctionLimits.Any
                    ? (byte)ItemCategory.Resource
                    : this.View.Category >= (byte)ItemCategory.Quest ? AuctionLimits.Any : (byte)(this.View.Category + 1);
                this.SearchFromFirstPage();
                break;
            case AuctionTarget.Tier:
                this.View.Tier = this.View.Tier == AuctionLimits.Any
                    ? (byte)0
                    : this.View.Tier >= HighestTier ? AuctionLimits.Any : (byte)(this.View.Tier + 1);
                this.SearchFromFirstPage();
                break;
            case AuctionTarget.Sort:
                this.View.Sort = this.View.Sort >= AuctionSort.PriceDescending ? AuctionSort.EndingSoon : this.View.Sort + 1;
                this.SearchFromFirstPage();
                break;
            case AuctionTarget.Previous:
                this.Turn(contents, -1);
                break;
            case AuctionTarget.Next:
                this.Turn(contents, 1);
                break;
            case AuctionTarget.Buy when index < contents.Found.Count && !contents.Found[index].Own:
                AuctionEntry found = contents.Found[index];

                if (found.Gold > _session.LocalPlayerGold)
                {
                    _hud.PushNotification(GameText.Get("auction.error.not_enough_gold"), NoticeTone.Warning);
                    break;
                }

                // Gold leaves the wallet for good: the first click asks, the second buys, at the price on screen.
                if (this.Confirmed((AuctionTarget.Buy, found.Id, found.Gold, 0, 0)))
                {
                    _ = _session.Auction.TryBuy(found.Id, found.Gold);
                }
                else
                {
                    this.View.ConfirmBuy = found.Id;
                }

                break;
            case AuctionTarget.Cancel when index < contents.Mine.Count:
                // The listing fee is not given back: the first click asks, the second cancels.
                if (this.Confirmed((AuctionTarget.Cancel, contents.Mine[index].Id, 0L, 0, 0)))
                {
                    _ = _session.Auction.TryCancel(contents.Mine[index].Id);
                }
                else
                {
                    this.View.ConfirmCancel = contents.Mine[index].Id;
                }

                break;
            case AuctionTarget.BagSlot when !BagSlots.Read(_session, index).IsEmpty:
                this.View.SellSlot = index;
                break;
            case AuctionTarget.Sell:
                this.Sell(contents);
                break;
            case AuctionTarget.Claim when index < contents.Claims.Count:
                _ = _session.Auction.TryClaim(contents.Claims[index].Id);
                break;
            case AuctionTarget.None:
            case AuctionTarget.Close:
            case AuctionTarget.Name:
            case AuctionTarget.Price:
            case AuctionTarget.Buy:
            case AuctionTarget.Cancel:
            case AuctionTarget.BagSlot:
            case AuctionTarget.Claim:
            default:
                break;
        }

        this.View.Touch();
    }

    private bool Confirmed((AuctionTarget Action, ulong Id, long Gold, int Slot, int Quantity) subject) =>
        _ask.Press(subject, _time.GetElapsedTime(0).TotalSeconds);

    private void Sell(AuctionContents contents)
    {
        ItemSlot item = this.View.SellSlot < 0 ? ItemSlot.Empty : BagSlots.Read(_session, this.View.SellSlot);
        long price = this.Price();
        if (item.IsEmpty)
        {
            return;
        }

        if (price < contents.Terms.MinPrice || price > contents.Terms.MaxPrice)
        {
            _hud.PushNotification(AuctionText.Reply(new AuctionReply(AuctionRequestKind.Create, AuctionResultCode.PriceOutOfRange)), NoticeTone.Warning);
            return;
        }

        // The window shows fee, tax and proceeds; only the second click lists.
        if (!this.Confirmed((AuctionTarget.Sell, item.ItemId, price, this.View.SellSlot, item.Quantity)))
        {
            this.View.ConfirmSell = true;
            return;
        }

        if (_session.Auction.TryCreate((ushort)this.View.SellSlot, (ushort)item.ItemId, item.Quantity, price))
        {
            this.View.SellSlot = -1;
            this.View.Price.Clear();
            this.Reprice();
        }
    }

    private long Price() => long.TryParse(this.View.Price.Text, NumberStyles.None, CultureInfo.InvariantCulture, out long price) ? price : 0L;

    private void Reprice()
    {
        this.View.ConfirmSell = false;
        this.View.SellFee = 0L;
        this.View.SellTax = 0L;
        this.View.SellProceeds = 0L;
        long price = this.Price();
        if (_hud.State.Auction is { } contents && price >= contents.Terms.MinPrice && price <= contents.Terms.MaxPrice)
        {
            // The server's arithmetic on the server's terms, so the window shows what will be charged.
            AuctionConfig terms = new() { FeePercent = contents.Terms.FeePercent, TaxPercent = contents.Terms.TaxPercent, MinFee = contents.Terms.MinFee };
            this.View.SellFee = AuctionRules.Fee(terms, price);
            this.View.SellTax = AuctionRules.Tax(terms, price);
            this.View.SellProceeds = AuctionRules.Proceeds(terms, price);
        }

        this.View.Touch();
    }

    private void Turn(AuctionContents contents, int step)
    {
        int last = Math.Max(0, (contents.Total - 1) / AuctionLimits.PageSize);
        int page = Math.Clamp(contents.Page + step, 0, last);
        if (page != contents.Page)
        {
            this.Search((ushort)page);
        }
    }

    private void SearchFromFirstPage()
    {
        this.View.Touch();
        this.Search(0);
    }

    private void Search(ushort page) =>
        _ = _session.Auction.TrySearch(new AuctionSearch(page, this.View.Category, this.View.Tier, this.View.Sort, this.Matching(this.View.Name.Text)));

    // Names are the client's language, so the client turns the typed words into item ids; id 0 matches nothing.
    private IReadOnlyList<ushort> Matching(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        List<ushort> ids = new(AuctionLimits.MaxSearchItemIds);
        CompareInfo compare = CultureInfo.InvariantCulture.CompareInfo;
        foreach (ItemCatalogEntry item in _session.Items.Rules.ItemCatalog.All)
        {
            if (item.Id <= ushort.MaxValue &&
                compare.IndexOf(_session.Items.GetDisplayName(item.Id), text.Trim(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0)
            {
                ids.Add((ushort)item.Id);
                if (ids.Count == AuctionLimits.MaxSearchItemIds)
                {
                    break;
                }
            }
        }

        return ids.Count == 0 ? [0] : ids;
    }

    private bool IsNear()
    {
        Vector2 me = _session.LocalPlayerInterpolatedPosition;
        IReadOnlyList<RemoteEntityView> remotes = _session.RemoteEntities;
        float reach = StationReach.NpcPx + CloseSlackPx;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView entity = remotes[i];
            if (entity.Kind == EntityKind.Npc && (_session.GetNpcCapabilities(entity.ArchetypeId) & NpcCapabilities.Auction) != 0 &&
                Vector2.DistanceSquared(me, entity.Position) <= reach * reach)
            {
                return true;
            }
        }

        return false;
    }
}
