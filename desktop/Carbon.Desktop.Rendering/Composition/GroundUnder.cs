// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Desktop.Rendering.World.Weathering.Trails;

namespace Carbon.Desktop.Rendering.Composition;

/// <summary>What the ground of a frame is drawn around.</summary>
/// <param name="Tower">The tower run, whose floor the arena shows.</param>
/// <param name="Roofs">How see-through each roof is, for the fires under them.</param>
/// <param name="Puddles">The puddles the rain splashes in.</param>
internal readonly record struct GroundUnder(ITowerSession Tower, RoofOpacity? Roofs = null, PuddleLayer? Puddles = null);
