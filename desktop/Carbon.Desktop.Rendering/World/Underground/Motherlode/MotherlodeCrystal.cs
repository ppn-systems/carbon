// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Underground.Motherlode;

/// <summary>A crystal of ore in the rock: where it is, its half height and how it leans, in radians.</summary>
internal readonly record struct MotherlodeCrystal(Vector2 At, float Size, float Lean);
