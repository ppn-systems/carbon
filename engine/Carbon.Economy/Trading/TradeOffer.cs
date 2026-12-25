// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Carbon.Items.Containers;

namespace Carbon.Economy.Trading;

/// <summary>What one side of a trade offers (ADR-059). Only its <see cref="TradeAgreement"/> changes it.</summary>
public sealed class TradeOffer
{
    private readonly List<PlayerTradeLine> _lines = new(TradeAgreement.MaxLines);
    private readonly ReadOnlyCollection<PlayerTradeLine> _view;

    internal TradeOffer() => _view = _lines.AsReadOnly();

    /// <summary>Gets the gold offered.</summary>
    public long Gold { get; private set; }

    /// <summary>Gets the offered lines: bag slot and the item as it was when offered, with the offered quantity.</summary>
    public IReadOnlyList<PlayerTradeLine> Lines => _view;

    internal void Replace(long gold, ReadOnlySpan<PlayerTradeLine> lines)
    {
        this.Gold = gold;
        _lines.Clear();
        for (int i = 0; i < lines.Length; i++)
        {
            _lines.Add(lines[i]);
        }
    }
}
