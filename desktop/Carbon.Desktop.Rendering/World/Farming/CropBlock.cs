// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Farming;

/// <summary>One rectangle of art pixels of a crop picture.</summary>
/// <param name="Column">Left edge, counted from the plant's middle.</param>
/// <param name="Row">Top edge, counted from the ground; negative is above it.</param>
/// <param name="Columns">Width in art pixels.</param>
/// <param name="Rows">Height in art pixels.</param>
/// <param name="Ink">The colour.</param>
internal readonly record struct CropBlock(int Column, int Row, int Columns, int Rows, CropInk Ink);
