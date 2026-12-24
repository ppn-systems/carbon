// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Trading;

/// <summary>How a swap ended. Anything but <see cref="Done"/> changed nothing.</summary>
public enum PlayerTradeExchangeResult : byte
{
    /// <summary>Items and gold changed hands.</summary>
    Done = 0,

    /// <summary>An offered slot no longer holds what was offered.</summary>
    OfferChanged = 1,

    /// <summary>A side cannot pay its gold or hold what it gets.</summary>
    GoldLimit = 2,

    /// <summary>A bag has no room for what it gets.</summary>
    NoSpace = 3,
}
