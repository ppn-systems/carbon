// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Creatures.Pets;

/// <summary>One pet in a stable (ADR-104 D8).</summary>
public sealed class PetRecord
{
    /// <summary>Gets or sets the monster archetype the pet was tamed from.</summary>
    public ushort Species { get; set; }

    /// <summary>Gets or sets the level, from 1.</summary>
    public byte Level { get; set; } = 1;

    /// <summary>Gets or sets the experience toward the next level.</summary>
    public uint Experience { get; set; }

    /// <summary>Gets or sets the fullness, 0 to 100.</summary>
    public float Fullness { get; set; } = 100f;

    /// <summary>Gets or sets the health as a fraction of the pet's maximum.</summary>
    public float Health { get; set; } = 1f;

    /// <summary>Gets or sets when a knocked out pet returns (unix milliseconds); 0 when well.</summary>
    public long KnockedOutUntilMs { get; set; }
}
