// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Construction;

namespace Carbon.Desktop.Gameplay.Input.WorldPresses;

/// <summary>
/// A press with a kit in hand places it. In Creative Mode, where a kit can also strike, only a turned one is placed.
/// </summary>
internal sealed class KitPress(IWorldSession session, BuildPaletteState palette) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        if (!session.TryGetHeldKit(out StructureKind type))
        {
            return false;
        }

        StructureRotation rotation = palette.RotationFor(session.StructureDefinitions, type);
        if (session.IsLocalPlayerCreative && rotation == StructureRotation.North)
        {
            return false;
        }

        _ = session.Building.TryPlaceStructure(press.TileX, press.TileY, type, rotation);
        return true;
    }
}
