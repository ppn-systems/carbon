// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Simulation.ECS.Components;

/// <summary>
/// Marks an entity currently operating in Creative Mode (zero-allocation unmanaged tag component, ADR-078).
/// </summary>
/// <param name="IsFlying">Whether Creative no-clip flight is currently active.</param>
public readonly record struct CreativeModeComponent(bool IsFlying);
