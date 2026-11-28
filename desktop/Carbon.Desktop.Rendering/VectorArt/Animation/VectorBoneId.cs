// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Rendering.VectorArt.Animation;

/// <summary>Articulated skeleton bone slots driven by declarative <c>.cvg.json</c> animation tracks.</summary>
public enum VectorBoneId : byte
{
    /// <summary>Root rig origin.</summary>
    Root = 0,

    /// <summary>Cape/cloak (promotes over torso when facing North).</summary>
    Cape = 1,

    /// <summary>Quadruped tail.</summary>
    Tail = 2,

    /// <summary>Left leg/boot.</summary>
    LegLeft = 3,

    /// <summary>Right leg/boot.</summary>
    LegRight = 4,

    /// <summary>Core body / chest armor.</summary>
    Body = 5,

    /// <summary>Off-hand back arm.</summary>
    ArmBack = 6,

    /// <summary>Cranium and eyes.</summary>
    Head = 7,

    /// <summary>Helm, hat, hood, or horns.</summary>
    Headgear = 8,

    /// <summary>Main weapon-bearing front arm.</summary>
    ArmFront = 9,

    /// <summary>Ambient spectral or rune aura.</summary>
    Aura = 10,

    /// <summary>Total bone slot count for fixed stack allocations.</summary>
    Count = 11,
}
