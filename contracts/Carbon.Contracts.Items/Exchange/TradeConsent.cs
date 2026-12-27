// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Contracts.Items.Exchange;

/// <summary>Who has locked and confirmed a trade, as one participant sees it (ADR-059).</summary>
[Flags]
public enum TradeConsent : byte
{
    /// <summary>Neither side has locked.</summary>
    None = 0,

    /// <summary>My offer is locked.</summary>
    MyLocked = 1,

    /// <summary>The partner's offer is locked.</summary>
    TheirLocked = 2,

    /// <summary>I confirmed.</summary>
    MyConfirmed = 4,

    /// <summary>The partner confirmed.</summary>
    TheirConfirmed = 8,
}
