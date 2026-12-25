// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Gameplay.Trade;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>A click on a trader opens the trade.</summary>
internal sealed class TraderPress(TradeInteraction trade) : IPressHandler
{
    public bool TryHandle(in WorldPress press) => trade.TryClick(press.Cursor);
}
