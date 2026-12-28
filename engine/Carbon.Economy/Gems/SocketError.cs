// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Gems;

/// <summary>Why a forge socket action was refused. A refusal spends and changes nothing.</summary>
public enum SocketError : byte
{
    /// <summary>The action ran.</summary>
    None = 0,

    /// <summary>A slot, socket or action outside its range, or an empty slot.</summary>
    InvalidRequest,

    /// <summary>The item has no such socket.</summary>
    NotSocketable,

    /// <summary>The socket already holds a gem.</summary>
    SocketFull,

    /// <summary>The socket holds no gem.</summary>
    SocketEmpty,

    /// <summary>The named slot holds no gem, rough gem or combinable gem.</summary>
    NotAGem,

    /// <summary>Fewer equal gems in the bag than one combination takes.</summary>
    NotEnoughGems,

    /// <summary>No room in the bag for the gem.</summary>
    BagFull,

    /// <summary>The fee is more than the wallet holds.</summary>
    NotEnoughGold,

    /// <summary>No forge in reach.</summary>
    OutOfRange,

    /// <summary>The socket is not drilled yet (ADR-197 D5).</summary>
    NotDrilled,
}
