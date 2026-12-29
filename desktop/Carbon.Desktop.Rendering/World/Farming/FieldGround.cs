// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Farming;

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>Which tiles of a field show tilled soil: the plots, and every sprinkler that stands against one.</summary>
internal static class FieldGround
{
    /// <summary>Whether a farm plot stands on the tile.</summary>
    public static bool IsPlot(BuildingGrid buildings, int x, int y) =>
        buildings.TryGetStructure(x, y, out StructureTile structure) && !structure.IsDestroyed && structure.Type == StructureKind.FarmPlot;

    /// <summary>Whether a sprinkler stands on the tile with a plot on one of its four sides: its bed is soil too.</summary>
    public static bool IsBed(BuildingGrid buildings, int x, int y) =>
        buildings.TryGetStructure(x, y, out StructureTile structure) && !structure.IsDestroyed &&
        FarmingRules.IsSprinkler(structure.Type) &&
        (IsPlot(buildings, x, y - 1) || IsPlot(buildings, x + 1, y) || IsPlot(buildings, x, y + 1) || IsPlot(buildings, x - 1, y));

    /// <summary>The sides of a tile that soil goes on into, where the field has no rim.</summary>
    public static PlotSides SoilBeside(BuildingGrid buildings, int x, int y)
    {
        PlotSides sides = PlotSides.None;
        sides |= IsSoil(buildings, x, y - 1) ? PlotSides.North : PlotSides.None;
        sides |= IsSoil(buildings, x + 1, y) ? PlotSides.East : PlotSides.None;
        sides |= IsSoil(buildings, x, y + 1) ? PlotSides.South : PlotSides.None;
        sides |= IsSoil(buildings, x - 1, y) ? PlotSides.West : PlotSides.None;
        return sides;
    }

    private static bool IsSoil(BuildingGrid buildings, int x, int y) => IsPlot(buildings, x, y) || IsBed(buildings, x, y);
}
