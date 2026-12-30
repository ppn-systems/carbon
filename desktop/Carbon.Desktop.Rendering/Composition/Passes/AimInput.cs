// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Construction;

namespace Carbon.Desktop.Rendering.Composition.Passes;

/// <summary>What the player points at.</summary>
/// <param name="Position">The point of the world under the cursor, or <see langword="null"/>.</param>
/// <param name="Palette">What is chosen to be built, or <see langword="null"/>.</param>
public readonly record struct AimInput(Vector2? Position, BuildPaletteState? Palette = null);
