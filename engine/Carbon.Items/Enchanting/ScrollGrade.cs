// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Items.Enchanting;

/// <summary>Grade of an Enchanting Scroll: sets the item tiers it works on and its rank odds (ADR-052).</summary>
public enum ScrollGrade : byte
{
    /// <summary>Not an enchanting scroll.</summary>
    None = 0,

    /// <summary>Minor scroll: low tiers, ranks I–III.</summary>
    Minor = 1,

    /// <summary>Greater scroll: up to tier 5, ranks I–IV.</summary>
    Greater = 2,

    /// <summary>Ancient scroll: any tier, ranks II–V (the only source of rank V).</summary>
    Ancient = 3,
}
