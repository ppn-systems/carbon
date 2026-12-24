// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Combat.Statuses.Config;

/// <summary>How praying at a shrine works (ADR-126 D10, D12).</summary>
public sealed class ShrineRule
{
    /// <summary>Gets how long a prayer takes, in seconds.</summary>
    public float PrayerSeconds { get; set; } = 2f;

    /// <summary>Gets how many shrines a character may use in one UTC day.</summary>
    public int DailyLimit { get; set; } = 3;
}
