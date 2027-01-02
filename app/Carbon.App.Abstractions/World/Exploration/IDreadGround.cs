// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.App.Abstractions.World.Exploration;

/// <summary>What <see cref="DreadSigns"/> asks of the ground about the hero, so that a sign stands where it may.</summary>
public interface IDreadGround
{
    /// <summary>Gets whether a tile is open floor with no actor, prop or structure on or beside it, and is not aimed at.</summary>
    bool IsClear(int tileX, int tileY);

    /// <summary>Gets whether a tile is still water with nobody on or beside it.</summary>
    bool IsStillWater(int tileX, int tileY);

    /// <summary>Gets whether a crystal stands on a tile with nobody beside it.</summary>
    bool IsCrystal(int tileX, int tileY);

    /// <summary>Gets whether a tile is rock that something can stand behind.</summary>
    bool IsRock(int tileX, int tileY);

    /// <summary>Gets whether a monster's warning lies over a place.</summary>
    bool IsWarned(Vector2 place);
}
