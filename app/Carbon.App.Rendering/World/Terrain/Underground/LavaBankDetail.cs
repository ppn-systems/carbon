// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Rendering.World.Terrain.Underground;

/// <summary>What the bank of a lake of lava is made of, and what lies in it: the land's own things, scorched.</summary>
internal enum LavaBankDetail : byte
{
    /// <summary>Black basalt with nothing in it.</summary>
    Basalt = 0,

    /// <summary>Scorched moss and dark roots, with glowing threads that die toward the edge.</summary>
    Roots = 1,

    /// <summary>Dried, cracked mud with grey stones.</summary>
    Mud = 2,

    /// <summary>Dark rock with crystals, red on the side of the lava.</summary>
    Crystals = 3,
}
