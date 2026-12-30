// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Core;

/// <summary>The collision layer bits of the server's simulation, one per kind of entity.</summary>
internal static class WorldLayers
{
    public const uint Player = 1U;

    public const uint Monster = 2U;

    public const uint Npc = 4U;

    public const uint Loot = 8U;

    public const uint Projectile = 16U;

    public const uint Pet = 32U;
}
