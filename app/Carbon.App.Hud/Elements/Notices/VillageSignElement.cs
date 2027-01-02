// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Status.Villages;

namespace Carbon.App.Hud.Elements.Notices;

/// <summary>The name of the village over its sign (ADR-152 D5).</summary>
internal sealed class VillageSignElement(HudSurface surface, IWorldTerrainView terrain) : CaptionElement(surface, terrain)
{
    private readonly IWorldTerrainView _terrain = terrain;

    protected override bool TryFind(out int tileX, out int tileY) =>
        NearbyVillageSign.TryFind(_terrain, out tileX, out tileY);

    protected override string? WordsAt(int tileX, int tileY) => VillageLookup.NameAt(_terrain, tileX, tileY);
}
