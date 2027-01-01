// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Activities.Runs;
using Carbon.App.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.App.Rendering.World.Weathering.Trails;

namespace Carbon.App.Rendering.Composition;

/// <summary>What the ground of a frame is drawn around.</summary>
/// <param name="Tower">The tower run, whose floor the arena shows.</param>
/// <param name="Roofs">How see-through each roof is, for the fires under them.</param>
/// <param name="Puddles">The puddles the rain splashes in.</param>
internal readonly record struct GroundUnder(ITowerSession Tower, RoofOpacity? Roofs = null, PuddleLayer? Puddles = null);
