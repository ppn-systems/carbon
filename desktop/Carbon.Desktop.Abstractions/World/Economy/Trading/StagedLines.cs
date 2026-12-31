// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Carbon.Contracts.Items.Traders;
using Carbon.Desktop.Abstractions.Hud;

namespace Carbon.Desktop.Abstractions.World.Economy.Trading;

/// <summary>
/// What a side of the merchant's basket does whatever it trades: holds its lines with their sum, waits for the answer to
/// a batch, remembers that prices moved, and pauses a press after a question (ADR-025 D18, D21).
/// </summary>
/// <typeparam name="TSubject">What an answer to a question of the side is given to.</typeparam>
/// <param name="capacity">Most lines.</param>
internal sealed class StagedLines<TSubject>(int capacity)
    where TSubject : IEquatable<TSubject>
{
    private readonly List<TradeBasketLine> _lines = new(capacity);
    private readonly AskFirst<TSubject> _ask = new();

    public IReadOnlyList<TradeBasketLine> Lines => _lines;

    public ReadOnlySpan<TradeBasketLine> Span => CollectionsMarshal.AsSpan(_lines);

    public int Count => _lines.Count;

    public bool IsFull => _lines.Count >= capacity;

    public bool IsPending { get; private set; }

    public bool PricesChanged { get; private set; }

    public long Total
    {
        get
        {
            long total = 0;
            for (int i = 0; i < _lines.Count; i++)
            {
                total += _lines[i].Subtotal;
            }

            return total;
        }
    }

    public TradeBasketLine this[int index] => _lines[index];

    public int IndexOf(int slot)
    {
        for (int i = 0; i < _lines.Count; i++)
        {
            if (_lines[i].Slot == slot)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Gets the units staged from <paramref name="slot"/>.</summary>
    public int QuantityAt(int slot)
    {
        int index = this.IndexOf(slot);
        return index >= 0 ? _lines[index].Quantity : 0;
    }

    /// <summary>Puts <paramref name="line"/> at <paramref name="index"/>, or at the end when there is none yet (-1).</summary>
    public void Put(int index, TradeBasketLine line)
    {
        if (index >= 0)
        {
            _lines[index] = line;
        }
        else
        {
            _lines.Add(line);
        }
    }

    public void RemoveAt(int index) => _lines.RemoveAt(index);

    public void MarkPricesChanged() => this.PricesChanged = true;

    /// <summary>What keeps a press from reaching the side's own questions.</summary>
    /// <returns>The step the press ends with, or <see langword="null"/> when it goes on.</returns>
    public TradeBasketStep? Held(TSubject subject, double now)
    {
        if (_lines.Count == 0)
        {
            return TradeBasketStep.Nothing;
        }

        if (this.IsPending)
        {
            return TradeBasketStep.Busy;
        }

        if (this.PricesChanged)
        {
            this.PricesChanged = false;
            this.Ask(subject, now);
            return TradeBasketStep.ConfirmPrices;
        }

        return _ask.IsDoubleClick(now) ? TradeBasketStep.Nothing : null;
    }

    public void Ask(TSubject subject, double now) => _ask.Ask(subject, now);

    /// <summary>Takes whether the batch left the client: if so, the side waits for the answer.</summary>
    public TradeBasketStep Committed(bool sent)
    {
        if (!sent)
        {
            return TradeBasketStep.Nothing;
        }

        this.IsPending = true;
        return TradeBasketStep.Sent;
    }

    /// <summary>
    /// Takes the server's answer. A success empties the side: the stock its own trade pushed may have arrived first and
    /// looked like a price change, so that goes too. A refusal keeps the lines.
    /// </summary>
    /// <returns><see langword="true"/> on success.</returns>
    public bool Answer(in TradeBatchReply reply)
    {
        this.IsPending = false;
        if (reply.IsOk)
        {
            _lines.Clear();
            this.PricesChanged = false;
            return true;
        }

        if (reply.Error == TradeBatchError.PricesChanged)
        {
            this.PricesChanged = true;
        }

        return false;
    }

    /// <summary>Forgets the lines, the questions and the answer waited for.</summary>
    public void Reset()
    {
        _lines.Clear();
        _ask.Reset();
        this.PricesChanged = false;
        this.IsPending = false;
    }
}
