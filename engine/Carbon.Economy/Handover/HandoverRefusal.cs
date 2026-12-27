// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Economy.Handover;

/// <summary>Why a bag and a purse cannot make a handover.</summary>
public enum HandoverRefusal
{
    /// <summary>A named slot no longer holds what was seen in it.</summary>
    SlotChanged,

    /// <summary>What comes does not fit in the bag.</summary>
    BagFull,

    /// <summary>The purse holds less than what is to be paid.</summary>
    NotEnoughGold,

    /// <summary>The gold that comes does not fit in the purse.</summary>
    PurseFull,
}
