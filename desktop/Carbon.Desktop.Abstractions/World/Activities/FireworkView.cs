// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Abstractions.World.Activities;

/// <summary>A festival firework in flight or bursting.</summary>
/// <param name="Position">Where it was lit, in world units.</param>
/// <param name="Kind">Which firework, 1 to 5.</param>
/// <param name="AgeSeconds">Seconds since it was lit.</param>
/// <param name="Number">Tells it from every other one the session has seen: a later one has a higher number.</param>
public readonly record struct FireworkView(Vector2 Position, byte Kind, float AgeSeconds, uint Number = 0)
{
    /// <summary>Seconds it rises before it bursts; its sound and its picture are both made to it.</summary>
    public const float RiseSeconds = 0.7f;
}
