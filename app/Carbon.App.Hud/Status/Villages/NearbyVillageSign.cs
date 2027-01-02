// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Status.Targeting;
using Carbon.Contracts.Maps.Building;

namespace Carbon.App.Hud.Status.Villages;

/// <summary>The village sign the hero stands by (ADR-152 D5).</summary>
internal static class NearbyVillageSign
{
    /// <summary>UI: within how many tiles of a sign its caption is shown; nothing is done at that distance.</summary>
    public const float CaptionTiles = NearbyCaption.CaptionTiles;

    /// <summary>Finds the nearest sign within <see cref="CaptionTiles"/> of the hero. Allocation-free.</summary>
    public static bool TryFind(IWorldTerrainView terrain, out int tileX, out int tileY) =>
        NearbyCaption.TryFind(terrain, StructureKind.VillageSign, out tileX, out tileY);
}
