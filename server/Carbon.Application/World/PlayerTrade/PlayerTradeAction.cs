// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.PlayerTrade;

/// <summary>A button press in the trade window (ADR-059).</summary>
internal enum PlayerTradeAction : byte
{
    /// <summary>Lock the own offer as it stands at the given revision.</summary>
    Lock = 1,

    /// <summary>Unlock the own offer; both locks and confirmations are cleared.</summary>
    Unlock = 2,

    /// <summary>Confirm the locked trade at the given revision, once the countdown ended.</summary>
    Confirm = 3,

    /// <summary>Cancel the trade (or withdraw the request).</summary>
    Cancel = 4,
}
