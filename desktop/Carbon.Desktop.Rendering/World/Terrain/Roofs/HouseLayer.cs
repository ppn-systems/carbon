// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs;

/// <summary>
/// A part of a house that is sorted with everything that stands: the front of one row of a room, or the roof of a room
/// that ends on one row. <see cref="FootY"/> is the line it is sorted by.
/// </summary>
internal readonly record struct HouseLayer(float FootY, int Room, int Row, bool IsRoof);
