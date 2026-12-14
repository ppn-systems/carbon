// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items;

/// <summary>
/// Mystery bounty contract rank displayed on the daily bounty board (ADR-077).
/// </summary>
public enum BountyTier : byte
{
    /// <summary>Entry-rank surface hunt (Cấp Đồng).</summary>
    Bronze = 0,

    /// <summary>Mid-rank surface hunt (Cấp Sắt).</summary>
    Iron = 1,

    /// <summary>High-rank cavern hunt (Cấp Bạc).</summary>
    Silver = 2,

    /// <summary>Apex elite/boss hunt (Cấp Vàng).</summary>
    Gold = 3,
}
