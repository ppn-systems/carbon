// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Maps.Biomes;

namespace Carbon.App.Rendering.World.Underground;

/// <summary>What shines and stirs in one square of the underworld's ground.</summary>
/// <param name="Region">The land of the square.</param>
/// <param name="Lava">How many of its tiles are molten.</param>
/// <param name="LavaMiddle">The middle of them, in world units.</param>
/// <param name="Bank">How many of its water tiles touch dry ground.</param>
/// <param name="BankMiddle">The middle of them.</param>
/// <param name="BankSide">From the middle of the first of them towards its dry neighbour, one tile long.</param>
/// <param name="First">One molten or water tile of the square, in world units.</param>
/// <param name="Second">Another, or the same.</param>
internal readonly record struct DeepGlowSquare(
    BiomeKind Region, int Lava, Vector2 LavaMiddle, int Bank, Vector2 BankMiddle, Vector2 BankSide, Vector2 First, Vector2 Second)
{
    /// <summary>Gets whether anything of the square shines or stirs.</summary>
    public bool IsLive => this.Lava > 0 || this.Bank > 0;
}
