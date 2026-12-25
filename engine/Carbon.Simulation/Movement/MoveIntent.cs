// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Simulation.Movement;

/// <summary>What a mover is told to do for one tick.</summary>
/// <param name="Direction">Input direction, normalized or not.</param>
/// <param name="Speed">Speed before terrain modifiers, in world units per second.</param>
/// <param name="Jump">Whether a jump was asked for.</param>
/// <param name="HullSpeed">Speed multiplier of the held boat (ADR-094); <c>0</c> without one.</param>
public readonly record struct MoveIntent(Vector2 Direction, float Speed, bool Jump = false, float HullSpeed = 0f);
