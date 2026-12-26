// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.PlayerTrade;
using Carbon.Desktop.Input;
using Carbon.Economy.Trading;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Gameplay.PlayerTrade;

/// <summary>
/// What the hand does in the open trade window: units in and out of the offer, the gold chips, and the Lock, Confirm and
/// Cancel buttons. Every press names the trade the window drew.
/// </summary>
/// <param name="session">World session.</param>
/// <param name="hud">HUD that draws the window.</param>
/// <param name="clock">Client clock.</param>
/// <param name="voice">Plays a moment of the trade.</param>
internal sealed class TradeWindowHand(IWorldSession session, HudOverlayRenderer hud, TimeProvider clock, Action<PlayerTradeSfxCue> voice)
{
    private readonly TradeOfferDraft _draft = new();
    private readonly OfferInFlight _inFlight = new(clock);
    private readonly LockPause _lockPause = new(clock);

    /// <summary>Takes the open trade as this frame shows it.</summary>
    public void Watch(PlayerTradeView trade) => _lockPause.Watch(trade);

    /// <summary>Handles a press on <paramref name="current"/>, the trade the window holds.</summary>
    /// <returns><see langword="true"/> when the press cancelled the trade and closed the window.</returns>
    public bool Handle(PlayerTradeView current, in DesktopInputFrame input, int width, int height)
    {
        if (!(input.LeftClickPressed || input.RightClickPressed))
        {
            return false;
        }

        // A press is aimed at the picture: it names the trade the window drew, not one that came in since.
        PlayerTradeView trade = hud.PlayerTradeWindow.Drawn is { } drawn && drawn.SessionId == current.SessionId ? drawn : current;
        bool right = input.RightClickPressed && !input.LeftClickPressed;
        (Vector2 mouse, int canvasWidth, int canvasHeight) = CanvasPointer.Of(hud, input.MouseScreenPosition, width, height);
        PlayerTradeTarget target = PlayerTradeLayout.For(canvasWidth, canvasHeight).HitTest(mouse, out int index);
        int units = right ? 1 : int.MaxValue;
        switch (target)
        {
            case PlayerTradeTarget.Cancel when !right:
                _ = session.PlayerTrade.TrySend(trade, PlayerTradeAction.Cancel);
                hud.PlayerTradeWindow.Show(null);
                return true;
            case PlayerTradeTarget.Lock when !right && _lockPause.TakesPress():
                this.Press(trade, trade.MyLocked ? PlayerTradeAction.Unlock : PlayerTradeAction.Lock);
                break;
            case PlayerTradeTarget.Confirm when !right && trade.CanConfirm(hud.State.FrameTime):
                this.Press(trade, PlayerTradeAction.Confirm);
                break;
            case PlayerTradeTarget.Bag when !trade.MyLocked:
                // Not "||": the draft takes the click also when the start already changed the offer.
                this.Offer(trade, this.Start(trade) | _draft.TryPut(index, units));
                break;
            case PlayerTradeTarget.MyOffer when !trade.MyLocked && index < trade.MyLines.Count:
                // The click names a line of the window; the offer on its way may already have moved or dropped it.
                this.Offer(trade, this.Start(trade) | _draft.TryTake(trade.MyLines[index].BagSlot, units));
                break;
            case PlayerTradeTarget.GoldChip when !trade.MyLocked:
                this.Offer(trade, this.Start(trade) | this.Chip(index, right));
                break;
            case PlayerTradeTarget.None:
            case PlayerTradeTarget.TheirOffer:
            case PlayerTradeTarget.Cancel:
            case PlayerTradeTarget.Lock:
            case PlayerTradeTarget.Confirm:
            case PlayerTradeTarget.Bag:
            case PlayerTradeTarget.MyOffer:
            case PlayerTradeTarget.GoldChip:
            default:
                break;
        }

        return false;
    }

    private void Press(PlayerTradeView trade, PlayerTradeAction action)
    {
        _ = session.PlayerTrade.TrySend(trade, action);
        voice(PlayerTradeSfxCue.Button);
    }

    // Starts the draft from the offer as it will be; true when the bag or purse no longer covers all of it.
    private bool Start(PlayerTradeView trade)
    {
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        session.CopyInventorySlots(bag);
        ReadOnlySpan<PlayerTradeLine> lines = _inFlight.Expected(trade, out long gold);
        return _draft.Start(bag, session.LocalPlayerGold, gold, lines);
    }

    // The chip after the steps clears.
    private bool Chip(int chip, bool subtract)
    {
        ReadOnlySpan<long> steps = PlayerTradeLayout.GoldSteps;
        return chip >= steps.Length ? _draft.TryClearGold() : _draft.TryAddGold(subtract ? -steps[chip] : steps[chip]);
    }

    private void Offer(PlayerTradeView trade, bool changed)
    {
        if (changed && session.PlayerTrade.TrySetOffer(trade, _draft.Gold, _draft.Lines))
        {
            _inFlight.Sent(trade, _draft.Gold, _draft.Lines);
        }
    }
}
