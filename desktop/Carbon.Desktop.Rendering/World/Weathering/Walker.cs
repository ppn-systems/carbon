// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>A player or a villager in view as the snow and the cold see them.</summary>
/// <param name="Id">The same from frame to frame.</param>
/// <param name="Foot">The point of the ground under them.</param>
/// <param name="Mouth">Where their breath leaves.</param>
/// <param name="Facing">The way they look.</param>
/// <param name="LeavesPrints">A player on foot on open snow.</param>
/// <param name="Breathes">Standing or riding in the open, not fallen, in a snow land.</param>
internal readonly record struct Walker(ulong Id, Vector2 Foot, Vector2 Mouth, Vector2 Facing, bool LeavesPrints, bool Breathes);
