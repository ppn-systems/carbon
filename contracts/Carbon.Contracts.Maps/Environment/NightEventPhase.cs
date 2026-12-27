// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Maps.Environment;

/// <summary>
/// Lifecycle stage of the current <see cref="NightEventKind"/> (ADR-068).
/// </summary>
public enum NightEventPhase : byte
{
    /// <summary>No event is warning or active.</summary>
    None = 0,

    /// <summary>Late-afternoon/dusk omen warning before nightfall (<c>17:30..19:00</c>).</summary>
    Warning = 1,

    /// <summary>Event is currently active during night hours (<c>19:00..05:00</c>).</summary>
    Active = 2,
}
