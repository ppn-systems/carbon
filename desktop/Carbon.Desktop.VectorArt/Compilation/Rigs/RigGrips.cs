// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.VectorArt.Compilation.Rigs;

/// <summary>Where a rig holds its weapon, seen from each side.</summary>
internal readonly record struct RigGrips(Vector2 South, Vector2 Side, Vector2 North);
