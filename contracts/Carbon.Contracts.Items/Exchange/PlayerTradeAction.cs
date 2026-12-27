// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items.Exchange;

/// <summary>A button press in the trade window (ADR-059). Values are stable on the wire.</summary>
public enum PlayerTradeAction : byte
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
