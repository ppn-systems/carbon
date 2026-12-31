// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Combat.Hitboxes;

/// <summary>The circular sector a blow sweeps.</summary>
/// <param name="Origin">Sector apex in world coordinates.</param>
/// <param name="Forward">Forward facing vector (normalized by the query).</param>
/// <param name="Radius">Maximum reach radius.</param>
/// <param name="HalfAngleRadians">Half-angle of the cone in radians (e.g. <c>Pi / 4</c> for a 90° cleave).</param>
public readonly record struct HitArc(Vector2 Origin, Vector2 Forward, float Radius, float HalfAngleRadians);
