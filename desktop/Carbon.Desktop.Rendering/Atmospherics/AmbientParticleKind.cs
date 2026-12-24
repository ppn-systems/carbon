// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>The kinds of ambient particle a biome sheds over the view.</summary>
public enum AmbientParticleKind : byte
{
    /// <summary>No particles.</summary>
    None = 0,

    /// <summary>White snowflakes, slow fall and wind drift.</summary>
    Snow = 1,

    /// <summary>Grey ash falling.</summary>
    Ash = 2,

    /// <summary>Orange embers rising; they glow at night.</summary>
    Embers = 3,

    /// <summary>Green-yellow spores wandering slowly; they glow faintly at night.</summary>
    Spores = 4,

    /// <summary>Pink petals tumbling down, like leaves.</summary>
    Petals = 5,

    /// <summary>Sand streaks blown sideways by the wind.</summary>
    Sand = 6,

    /// <summary>Green leaves drifting down under a forest.</summary>
    Leaves = 7,

    /// <summary>Pale pollen floating over meadows.</summary>
    Pollen = 8,
}
