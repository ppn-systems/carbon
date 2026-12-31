// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.World.Economy.Trading;

/// <summary>The stock the staged lines were priced by.</summary>
internal sealed class PricedStock
{
    private TraderView? _by;

    /// <summary>Takes the stock a line was just priced by, when none is held yet.</summary>
    public void Remember(TraderView trader) => _by ??= trader;

    /// <summary>Takes the latest stock.</summary>
    /// <param name="trader">The stock.</param>
    /// <param name="restocked">Whether the trader restocked since.</param>
    /// <returns><see langword="true"/> when it is another stock than the lines were priced by.</returns>
    public bool Follow(TraderView trader, out bool restocked)
    {
        TraderView? before = _by;
        _by = trader;
        restocked = before is not null && before.Epoch != trader.Epoch;
        return before is not null && !ReferenceEquals(trader, before);
    }

    public void Forget() => _by = null;
}
