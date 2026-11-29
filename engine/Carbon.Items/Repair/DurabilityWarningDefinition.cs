// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Items.Repair;

/// <summary>
/// The durability shares (in percent of the item's maximum) at which the client colours the durability bar and the
/// server sends the one-time "about to break" alert (ADR-035).
/// </summary>
public sealed record DurabilityWarningDefinition
{
    /// <summary>Gets or sets the share at or below which the bar turns yellow.</summary>
    public int LowPercent { get; set; }

    /// <summary>Gets or sets the share at or below which the bar turns red and the owner is warned once.</summary>
    public int CriticalPercent { get; set; }
}
