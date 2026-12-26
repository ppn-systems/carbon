// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.Economy.Trading;

/// <summary>
/// An offer being made (ADR-059), built on the bag and purse it was started from: a line never names what that bag does not
/// hold, so the draft always passes <see cref="PlayerTradeOfferCheck"/> against them. One instance is started again and
/// again; nothing is allocated after it is made.
/// </summary>
public sealed class TradeOfferDraft
{
    private readonly ItemSlot[] _bag = new ItemSlot[PlayerInventoryLayout.BagLimit];
    private readonly PlayerTradeLine[] _lines = new PlayerTradeLine[TradeAgreement.MaxLines];
    private int _count;
    private long _purse;

    /// <summary>Gets the gold offered.</summary>
    public long Gold { get; private set; }

    /// <summary>Gets the offered lines, in the order they were put in.</summary>
    public ReadOnlySpan<PlayerTradeLine> Lines => _lines.AsSpan(0, _count);

    /// <summary>
    /// Starts from an offer on a bag and a purse. What they no longer cover is left out: a line whose slot holds another
    /// item, the units above a stack and the gold above the purse.
    /// </summary>
    /// <param name="bag">The slots of the bag.</param>
    /// <param name="purse">The gold in the purse.</param>
    /// <param name="gold">Gold already offered.</param>
    /// <param name="offered">Lines already offered.</param>
    /// <returns><see langword="true"/> when something of the offer was left out or trimmed: the draft already differs from it.</returns>
    public bool Start(ReadOnlySpan<ItemSlot> bag, long purse, long gold, ReadOnlySpan<PlayerTradeLine> offered)
    {
        Array.Clear(_bag);
        bag[..Math.Min(bag.Length, _bag.Length)].CopyTo(_bag);
        _purse = Math.Max(0L, purse);
        this.Gold = Math.Clamp(gold, 0L, _purse);
        _count = 0;
        bool trimmed = this.Gold != gold;
        foreach (PlayerTradeLine line in offered)
        {
            if (line.BagSlot < _bag.Length && _count < _lines.Length && this.IndexOf(line.BagSlot) < 0 &&
                _bag[line.BagSlot].ItemId == line.Item.ItemId)
            {
                int units = Math.Min(line.Item.Quantity, this.Offerable(line.BagSlot));
                if (units > 0)
                {
                    _lines[_count++] = this.Line(line.BagSlot, units);
                    trimmed |= units != line.Item.Quantity;
                }
            }
        }

        return trimmed || _count != offered.Length;
    }

    /// <summary>Puts more units of a bag slot in, up to the stack.</summary>
    /// <returns><see langword="false"/> when the offer did not change.</returns>
    public bool TryPut(int bagSlot, int units)
    {
        if ((uint)bagSlot >= (uint)_bag.Length || units <= 0)
        {
            return false;
        }

        int at = this.IndexOf(bagSlot);
        int held = at < 0 ? 0 : _lines[at].Item.Quantity;
        int next = (int)Math.Min((long)held + units, this.Offerable(bagSlot));
        if (next <= held || (at < 0 && _count >= _lines.Length))
        {
            return false;
        }

        _lines[at < 0 ? _count++ : at] = this.Line(bagSlot, next);
        return true;
    }

    /// <summary>Takes units of a bag slot out again; a line with none left goes.</summary>
    /// <returns><see langword="false"/> when the slot is not offered.</returns>
    public bool TryTake(int bagSlot, int units)
    {
        int at = this.IndexOf(bagSlot);
        if (at < 0 || units <= 0)
        {
            return false;
        }

        int left = _lines[at].Item.Quantity - Math.Min(units, _lines[at].Item.Quantity);
        if (left > 0)
        {
            _lines[at] = this.Line(bagSlot, left);
        }
        else
        {
            Array.Copy(_lines, at + 1, _lines, at, _count - at - 1);
            _count--;
        }

        return true;
    }

    /// <summary>Raises or lowers the offered gold, between none and the whole purse.</summary>
    /// <returns><see langword="false"/> when the offer did not change.</returns>
    public bool TryAddGold(long delta) => this.TrySetGold(this.Gold + delta);

    /// <summary>Takes all the offered gold out.</summary>
    /// <returns><see langword="false"/> when none was offered.</returns>
    public bool TryClearGold() => this.TrySetGold(0L);

    private bool TrySetGold(long gold)
    {
        gold = Math.Clamp(gold, 0L, _purse);
        if (gold == this.Gold)
        {
            return false;
        }

        this.Gold = gold;
        return true;
    }

    // The wire names units in sixteen bits.
    private int Offerable(int bagSlot) => _bag[bagSlot].IsEmpty ? 0 : Math.Min(_bag[bagSlot].Quantity, ushort.MaxValue);

    private PlayerTradeLine Line(int bagSlot, int units) => new((ushort)bagSlot, _bag[bagSlot] with { Quantity = units });

    private int IndexOf(int bagSlot)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_lines[i].BagSlot == bagSlot)
            {
                return i;
            }
        }

        return -1;
    }
}
