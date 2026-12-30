// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Farming.Harvesting;
using Carbon.Application.World.Farming.Plots;

namespace Carbon.Application.World.Farming;

/// <summary>The parts of a world's fields that the world itself calls. A world without fields has none.</summary>
/// <param name="Hand">The work of a hand.</param>
/// <param name="Built">Plots following what is built.</param>
/// <param name="Shelter">Roofs and sprinklers.</param>
/// <param name="Chunks">The plots of a chunk.</param>
/// <param name="Import">Reading the plots back.</param>
/// <param name="Pace">The saves after a harvest, or null where plots are not stored.</param>
/// <param name="Debug">The debug field.</param>
internal sealed record FarmFields(
    FarmHand Hand,
    BuiltPlots Built,
    PlotShelter Shelter,
    PlotChunkState Chunks,
    PlotImport Import,
    HarvestSavePace? Pace,
    DebugField Debug);
