// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Abstractions.World.Seasons;

/// <summary>A festival firework in flight or bursting.</summary>
/// <param name="Position">Where it was lit, in world units.</param>
/// <param name="Kind">Which firework, 1 to 5.</param>
/// <param name="AgeSeconds">Seconds since it was lit.</param>
public readonly record struct FireworkView(Vector2 Position, byte Kind, float AgeSeconds);
