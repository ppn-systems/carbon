// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Gameplay.Input.WorldPresses;

/// <summary>
/// A press with a kit in hand places it. In Creative Mode, where a kit can also strike, only a turned one is placed.
/// </summary>
internal sealed class KitPress(IBuildingRequests building, IWorldConstructionView construction, IWorldInventoryView inventory, IWorldCombatView combat, BuildPaletteState palette) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        if (!inventory.TryGetHeldKit(out StructureKind type))
        {
            return false;
        }

        StructureRotation rotation = palette.RotationFor(construction.StructureDefinitions, type);
        if (combat.IsLocalPlayerCreative && rotation == StructureRotation.North)
        {
            return false;
        }

        _ = building.TryPlaceStructure(press.TileX, press.TileY, type, rotation);
        return true;
    }
}
