// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Abstractions.World.Construction;
using Carbon.App.Rendering.World;

namespace Carbon.App.Rendering.Composition.Passes;

/// <summary>What the player points at.</summary>
/// <param name="Position">The point of the world under the cursor, or <see langword="null"/>.</param>
/// <param name="Palette">What is chosen to be built, or <see langword="null"/>.</param>
/// <param name="Charge">The charge to show on the aimed tile.</param>
public readonly record struct AimInput(Vector2? Position, BuildPaletteState? Palette = null, ChargeAim Charge = default);
