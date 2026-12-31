// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Audio;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Economy.PlayerTrade;
using Carbon.Desktop.Hud.Elements;
using Carbon.Economy.Trading;
using Carbon.Items.Containers;

namespace Carbon.Desktop.Hud.Windows.Storage;

/// <summary>
/// What the hand does in the open trade window: units in and out of the offer, the gold chips, and the Lock, Confirm and
/// Cancel buttons. Every press names the trade the window drew.
/// </summary>
/// <param name="window">The player trade window.</param>
/// <param name="state">The HUD state, for the frame's clock.</param>
/// <param name="lockPause">Holds the Lock button back after its meaning changed.</param>
/// <param name="clock">Client clock.</param>
/// <param name="voice">Plays a moment of the trade.</param>
internal sealed class PlayerTradeGestures(PlayerTradeWindow window, HudUiState state, LockPause lockPause, TimeProvider clock, Action<PlayerTradeSfxCue> voice)
{
    private readonly TradeOfferDraft _draft = new();
    private readonly OfferInFlight _inFlight = new(clock);

    /// <summary>Handles a press on <paramref name="current"/>, the trade the window holds.</summary>
    /// <returns><see langword="true"/> when the press cancelled the trade and closed the window.</returns>
    public bool Handle(IWorldEconomyView economy, IWorldInventoryView inventory, IPlayerTradeSession playerTrade, PlayerTradeView current,
        in HudWindowInput input)
    {
        if (!(input.LeftPressed || input.RightPressed))
        {
            return false;
        }

        // A press is aimed at the picture: it names the trade the window drew, not one that came in since.
        PlayerTradeView trade = window.Drawn is { } drawn && drawn.SessionId == current.SessionId ? drawn : current;
        bool right = input.RightPressed && !input.LeftPressed;
        PlayerTradeTarget target = PlayerTradeLayout.For(input.ViewportWidth, input.ViewportHeight).HitTest(input.Mouse, out int index);
        int units = right ? 1 : int.MaxValue;
        switch (target)
        {
            case PlayerTradeTarget.Cancel when !right:
                _ = playerTrade.TryCancel(trade);
                window.Show(null);
                return true;
            case PlayerTradeTarget.Lock when !right && lockPause.TakesPress():
                _ = trade.MyLocked ? playerTrade.TryUnlock(trade) : playerTrade.TryLock(trade);
                voice(PlayerTradeSfxCue.Button);
                break;
            case PlayerTradeTarget.Confirm when !right && trade.CanConfirm(state.FrameTime):
                _ = playerTrade.TryConfirm(trade);
                voice(PlayerTradeSfxCue.Button);
                break;
            case PlayerTradeTarget.Bag when !trade.MyLocked:
                // Not "||": the draft takes the click also when the start already changed the offer.
                this.Offer(playerTrade, trade, this.Start(economy, inventory, trade) | _draft.TryPut(index, units));
                break;
            case PlayerTradeTarget.MyOffer when !trade.MyLocked && index < trade.MyLines.Count:
                // The click names a line of the window; the offer on its way may already have moved or dropped it.
                this.Offer(playerTrade, trade, this.Start(economy, inventory, trade) | _draft.TryTake(trade.MyLines[index].BagSlot, units));
                break;
            case PlayerTradeTarget.GoldChip when !trade.MyLocked:
                this.Offer(playerTrade, trade, this.Start(economy, inventory, trade) | this.Chip(index, right));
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

    // Starts the draft from the offer as it will be; true when the bag or purse no longer covers all of it.
    private bool Start(IWorldEconomyView economy, IWorldInventoryView inventory, PlayerTradeView trade)
    {
        Span<ItemSlot> bag = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(bag);
        ReadOnlySpan<PlayerTradeLine> lines = _inFlight.Expected(trade, out long gold);
        return _draft.Start(bag, economy.LocalPlayerGold, gold, lines);
    }

    // The chip after the steps clears.
    private bool Chip(int chip, bool subtract)
    {
        ReadOnlySpan<long> steps = PlayerTradeLayout.GoldSteps;
        return chip >= steps.Length ? _draft.TryClearGold() : _draft.TryAddGold(subtract ? -steps[chip] : steps[chip]);
    }

    private void Offer(IPlayerTradeSession playerTrade, PlayerTradeView trade, bool changed)
    {
        if (changed && playerTrade.TrySetOffer(trade, _draft.Gold, _draft.Lines))
        {
            _inFlight.Sent(trade, _draft.Gold, _draft.Lines);
        }
    }
}
