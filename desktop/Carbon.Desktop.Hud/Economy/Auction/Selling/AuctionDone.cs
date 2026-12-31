// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Auctions;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Economy.Auction.Selling;

/// <summary>
/// What was just bought or listed, kept on the stage once the server said so, until something else is chosen. Its name,
/// amount and price are those the question was asked with.
/// </summary>
internal sealed class AuctionDone
{
    private AuctionRequestKind _asked;
    private bool _waiting;

    /// <summary>Gets the stack that stays on the stage, empty while there is none.</summary>
    public ItemSlot Item { get; private set; }

    /// <summary>Gets what it cost, or what it is listed for.</summary>
    public long Gold { get; private set; }

    /// <summary>Gets what the server accepted.</summary>
    public AuctionRequestKind Request { get; private set; }

    /// <summary>Gets whether something is shown.</summary>
    public bool Shown { get; private set; }

    /// <summary>Gets a number that changes each time something new is shown.</summary>
    public int Serial { get; private set; }

    /// <summary>
    /// Gets whether what was done stands in the pane of <paramref name="tab"/>: a purchase on the search page, a listing
    /// beside the own ones. Drawing, pressing and focus all ask this.
    /// </summary>
    public bool StandsOn(AuctionTab tab) =>
        this.Shown && tab == (this.Request == AuctionRequestKind.Buy ? AuctionTab.Search : AuctionTab.Mine);

    /// <summary>Takes that <paramref name="request"/> was asked about <paramref name="item"/>.</summary>
    public void Ask(AuctionRequestKind request, in ItemSlot item, long gold)
    {
        this.Clear();
        _asked = request;
        _waiting = true;
        this.Item = item;
        this.Gold = gold;
    }

    /// <summary>Takes an answer; a refusal shows nothing.</summary>
    public void Answer(AuctionReply reply)
    {
        if (!_waiting || reply.Request != _asked)
        {
            return;
        }

        _waiting = false;
        if (reply.Result == Carbon.Contracts.Items.Auctions.AuctionResultCode.Ok)
        {
            this.Shown = true;
            this.Request = reply.Request;
            this.Serial++;
        }
    }

    /// <summary>Forgets it: something else was chosen.</summary>
    public void Clear()
    {
        _waiting = false;
        this.Shown = false;
    }
}
