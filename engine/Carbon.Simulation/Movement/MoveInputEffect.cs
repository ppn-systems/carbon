// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Simulation.Movement;

/// <summary>What one move input changed of a <see cref="MoverState"/>.</summary>
/// <param name="Jumped">A jump started: the jump arc and the collider changed.</param>
/// <param name="Steered">The velocity and whether it is a boat's were set.</param>
public readonly record struct MoveInputEffect(bool Jumped, bool Steered);
