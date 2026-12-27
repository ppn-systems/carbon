// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Adventures.Bounties;

/// <summary>
/// Mystery bounty contract rank displayed on the daily bounty board (ADR-077).
/// </summary>
public enum BountyTier : byte
{
    /// <summary>Starter surface hunt (Cấp Gỗ).</summary>
    Wood = 0,

    /// <summary>Low-rank surface hunt (Cấp Đồng).</summary>
    Bronze = 1,

    /// <summary>Mid-rank surface hunt (Cấp Sắt).</summary>
    Iron = 2,

    /// <summary>Veteran surface hunt (Cấp Bạc).</summary>
    Silver = 3,

    /// <summary>Cavern hunt (Cấp Vàng).</summary>
    Gold = 4,

    /// <summary>Deep cavern hunt (Cấp Bạch Kim).</summary>
    Platinum = 5,

    /// <summary>Elite hunt (Cấp Huyền Thiết).</summary>
    Mythril = 6,

    /// <summary>Apex boss hunt (Cấp Thần Thoại).</summary>
    Mythic = 7,
}
