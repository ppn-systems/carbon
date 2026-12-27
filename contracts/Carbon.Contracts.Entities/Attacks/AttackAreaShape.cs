// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Entities.Attacks;

/// <summary>
/// Hit area geometry for area-resolving attacks (spells and leap impacts) and their client ground telegraphs.
/// </summary>
public enum AttackAreaShape : byte
{
    /// <summary>Circle of the attack area radius around the locked target point (spell) or landing point (leap).</summary>
    Circle = 0,

    /// <summary>Cone from the attacker along the locked direction with the configured half-angle.</summary>
    Cone = 1
}
