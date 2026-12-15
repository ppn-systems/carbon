// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Items.LuckyWheel;

/// <summary>JSON shape of <c>resources/config/lucky_wheel.json</c> (ADR-082). Compiled by <see cref="LuckyWheelTable"/>.</summary>
public sealed record LuckyWheelDocument
{
    /// <summary>Gets or sets the schema version.</summary>
    public int Version { get; set; }

    /// <summary>Gets or sets the <c>items.json</c> code of the ticket consumed per spin (default <c>lucky_spin_ticket</c>).</summary>
    public string TicketItem { get; set; } = string.Empty;

    /// <summary>Gets or sets the ticket cost of a single spin.</summary>
    public int SingleSpinCost { get; set; } = 1;

    /// <summary>Gets or sets the number of rolls performed by a multi-spin action.</summary>
    public int MultiSpinCount { get; set; } = 10;

    /// <summary>Gets or sets the ticket cost of a multi-spin action.</summary>
    public int MultiSpinCost { get; set; } = 10;

    /// <summary>Gets or sets the ordered radial prize wedges (<c>0..N-1</c> clockwise from 12 o'clock).</summary>
    public IReadOnlyList<LuckyWheelWedgeDefinition> Wedges { get; set; } = [];
}
