// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Abstractions.World.Exploration;

/// <summary>What <see cref="Dread"/> is told about the hero at one moment.</summary>
/// <param name="Underworld">Whether the hero stands in the underworld; the rest is not read elsewhere.</param>
/// <param name="AscentTiles">How far the nearest known way up is, in tiles; infinite while none is known.</param>
/// <param name="Light">How much light the hero stands in, from 0 (none) to 1.</param>
/// <param name="Company">Whether another player is near.</param>
/// <param name="ByFire">Whether a fire burns beside the hero.</param>
/// <param name="InFight">Whether a fight is on.</param>
/// <param name="Happened">Whether something else happened since the last moment, so that the quiet begins anew.</param>
public readonly record struct DreadSurroundings(
    bool Underworld,
    float AscentTiles,
    float Light,
    bool Company,
    bool ByFire,
    bool InFight,
    bool Happened = false);
