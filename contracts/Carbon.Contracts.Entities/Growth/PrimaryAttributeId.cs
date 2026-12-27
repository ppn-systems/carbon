// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Growth.C2S;

namespace Carbon.Contracts.Entities.Growth;

/// <summary>
/// Direct 1-to-1 unlimited character attribute identifiers allocatable via <see cref="EntityAllocatePoint"/> and
/// persisted in progression blobs (ADR-080). Per-point effects come from the server's <c>progression.json</c>;
/// ids are persisted, so never renumber.
/// </summary>
public enum PrimaryAttributeId : ushort
{
    /// <summary>MaxHealth: +20 max health per step.</summary>
    MaxHealth = 0,

    /// <summary>MaxMana: +20 max mana per step.</summary>
    MaxMana = 1,

    /// <summary>Attack: +2.5% physical attack multiplier per step.</summary>
    Attack = 2,

    /// <summary>SpellPower: +2.5% magic spell power multiplier per step.</summary>
    SpellPower = 3,

    /// <summary>Defense: +2.0 physical defense rating per step.</summary>
    Defense = 4,

    /// <summary>MagicResist: +2.0 magic resist rating per step.</summary>
    MagicResist = 5,

    /// <summary>MaxStamina: +10 max stamina per step (capped, ADR-080).</summary>
    MaxStamina = 6,

    /// <summary>Critical: +1% crit chance and +3% crit damage per step (capped, ADR-080).</summary>
    Critical = 7,

    /// <summary>Agility: +1% attack speed, +0.75% move speed, and +2 evasion per step (capped, ADR-080).</summary>
    Agility = 8,
}
