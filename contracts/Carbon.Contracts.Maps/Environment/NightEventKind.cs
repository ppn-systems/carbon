// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Maps.Environment;

/// <summary>
/// Server-authoritative special nocturnal world event kinds (ADR-068).
/// </summary>
public enum NightEventKind : byte
{
    /// <summary>No special nocturnal world event.</summary>
    None = 0,

    /// <summary>Crimson Blood Moon: empowers Overworld monsters, darkens skies with crimson light, and boosts rewards.</summary>
    BloodMoon = 1,
}
