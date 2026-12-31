// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Structures.Lighting;

/// <summary>One rectangle of a flame's picture, in cells; row 0 is the top. Later blocks paint over earlier ones.</summary>
/// <param name="Column">Left cell.</param>
/// <param name="Row">Top cell.</param>
/// <param name="Columns">Width in cells.</param>
/// <param name="Rows">Height in cells.</param>
/// <param name="Layer">0 the outer colour, 3 the core.</param>
internal readonly record struct FlameBlock(int Column, int Row, int Columns, int Rows, int Layer);
