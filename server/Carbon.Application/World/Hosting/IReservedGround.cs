// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Hosting;

/// <summary>Says whether ground is kept free of a player's structures.</summary>
internal interface IReservedGround
{
    /// <summary>Gets whether the structure would stand on reserved ground. Call under the world lock.</summary>
    bool IsReserved(int tileX, int tileY, StructureKind type, StructureRotation rotation);
}
