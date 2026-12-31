// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Compiled;

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;

/// <summary>A thing on a flat roof, and the upper left corner of its box in world pixels.</summary>
internal readonly record struct DeckThing(CompiledHouseArt Art, float X, float Y);
