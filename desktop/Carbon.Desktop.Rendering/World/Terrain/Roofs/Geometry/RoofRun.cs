// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Roofs.Geometry;

/// <summary>
/// A rectangle of tiles of an irregular roof: columns <see cref="X0"/> (inclusive) to <see cref="X1"/> (exclusive) over
/// <see cref="Rows"/> rows from <see cref="Row"/>. A row over a front is shorter than its tiles.
/// </summary>
internal readonly record struct RoofRun(int X0, int X1, int Row, int Rows, bool Front);
