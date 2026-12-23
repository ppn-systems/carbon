// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Maps.Data;

/// <summary>Where a colliding prop stands on the ground, in world units.</summary>
internal readonly record struct PropCircle(Vector2 Center, float Radius);
