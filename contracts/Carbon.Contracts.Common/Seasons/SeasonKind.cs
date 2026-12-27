// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Common.Seasons;

/// <summary>A seasonal event of the world (ADR-109 D1). The value indexes <c>festival.json</c> and the season's token.</summary>
public enum SeasonKind : byte
{
    /// <summary>No event is running.</summary>
    None = 0,

    /// <summary>Tết Nguyên đán, the lunar new year.</summary>
    Tet = 1,

    /// <summary>Giỗ Tổ Hùng Vương, the 10th day of the 3rd lunar month.</summary>
    HungKings = 2,

    /// <summary>Tết Trung thu, the Mid-Autumn festival.</summary>
    MidAutumn = 3,

    /// <summary>Halloween.</summary>
    Halloween = 4,

    /// <summary>Christmas.</summary>
    Christmas = 5,
}
