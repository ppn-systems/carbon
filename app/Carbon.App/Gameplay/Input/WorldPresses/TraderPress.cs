// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Gameplay.Trade;

namespace Carbon.App.Gameplay.Input.WorldPresses;

/// <summary>A click on a trader opens the trade.</summary>
internal sealed class TraderPress(TraderSearch traders) : IPressHandler
{
    public bool TryHandle(in WorldPress press) => traders.TryClick(press.Cursor);
}
