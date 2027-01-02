// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Contracts.Entities.Presence;

/// <summary>
/// Compact replicated bitmask of visible status effects and rare per-spawn actor traits shown on nearby entities
/// (ADR-067).
/// </summary>
[Flags]
public enum ActorVisualEffectMask : ushort
{
    /// <summary>No replicated status or trait visual effect active.</summary>
    None = 0,

    /// <summary>Entity is rooted in sticky slime goo (<c>slimed</c>).</summary>
    Slimed = 1 << 0,

    /// <summary>Entity is surged by battle frenzy / war haste (<c>war_haste</c>).</summary>
    WarHaste = 1 << 1,

    /// <summary>Slime carries the rare sticky <c>slimed</c> trait rolled at spawn.</summary>
    RareSlimedTrait = 1 << 2,

    /// <summary>Entity is burning (<c>burning</c>).</summary>
    Burning = 1 << 3,

    /// <summary>Entity is poisoned (<c>poisoned</c>).</summary>
    Poisoned = 1 << 4,

    /// <summary>Entity is bleeding (<c>bleeding</c>).</summary>
    Bleeding = 1 << 5,

    /// <summary>Entity is frosted (<c>frostbite</c>).</summary>
    Frostbite = 1 << 6,

    /// <summary>Entity is stunned (<c>stunned</c>).</summary>
    Stunned = 1 << 7,

    /// <summary>Entity is slowed (<c>slowed</c>).</summary>
    Slowed = 1 << 8,

    /// <summary>Entity has an active defensive aegis (<c>iron_aegis</c>).</summary>
    IronAegis = 1 << 9,

    /// <summary>Thrown off their mount by a hit (ADR-105 D4): others draw them on foot.</summary>
    Unsaddled = 1 << 10,

    /// <summary>Born in sight and not yet acting (ADR-134): clients draw its arrival.</summary>
    Arriving = 1 << 11,

    /// <summary>Entity is weakened (<c>weakness</c>).</summary>
    Weakened = 1 << 12,

    /// <summary>Entity is blinded (<c>blindness</c>).</summary>
    Blinded = 1 << 13,

    /// <summary>Preparing a journey by waystone, recall scroll or balloon (ADR-187 D5): clients draw the runes.</summary>
    Preparing = 1 << 14,

    /// <summary>Lies hidden (ADR-227 D10): clients draw nearly nothing of it, and it emerging once the bit is gone.</summary>
    Hidden = 1 << 15,
}
