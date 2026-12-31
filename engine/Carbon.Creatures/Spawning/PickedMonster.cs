// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Creatures.Spawning;

/// <summary>A monster the placer has picked: what comes, where, and how it is to be counted.</summary>
/// <param name="Position">Where it comes into the world.</param>
/// <param name="MonsterIndex">Its species or elite variant in the catalog.</param>
/// <param name="OriginDistance">Distance from the world's origin, which scales it.</param>
/// <param name="NightOnly">Whether it leaves when the night ends.</param>
/// <param name="IsSeen">Whether it comes where a player may see it.</param>
internal readonly record struct PickedMonster(Vector2 Position, ushort MonsterIndex, float OriginDistance, bool NightOnly, bool IsSeen);
