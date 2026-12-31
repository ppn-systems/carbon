// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Application.World.Core.Combat;

/// <summary>How a player was when they began to hold still.</summary>
/// <param name="Origin">Where they stood.</param>
/// <param name="Health">Their health at the last look; losing any since then disturbs.</param>
/// <param name="LastBlow">The tick of the last blow taken or dealt when they began; a later one disturbs.</param>
/// <param name="Riding">Whether they rode then.</param>
internal readonly record struct Quiet(Vector2 Origin, float Health, ulong LastBlow, bool Riding);
