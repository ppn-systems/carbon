// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.VectorArt.Animation.Poses;

/// <summary>
/// What a strike hit, which picks its impact particles (<c>impactMaterial</c> in a monster rig;
/// docs/art/combat-animation.md §3.4).
/// </summary>
public enum ImpactMaterial : byte
{
    /// <summary>Animals, people and players: droplets and a puff.</summary>
    Flesh = 0,

    /// <summary>Trees, wooden structures and treants: splinters.</summary>
    Wood = 1,

    /// <summary>Rocks, ores and golems: chips and sparks.</summary>
    Stone = 2,

    /// <summary>Skeletons and the armoured dead: pale shards.</summary>
    Bone = 3,

    /// <summary>Slimes and jellies: green blobs.</summary>
    Slime = 4,

    /// <summary>Spirits: pale violet motes.</summary>
    Spectral = 5,

    /// <summary>Creatures of fire: sparks and cinders.</summary>
    Ember = 6,

    /// <summary>Shelled and insect creatures: dark brown flakes.</summary>
    Chitin = 7,
}
