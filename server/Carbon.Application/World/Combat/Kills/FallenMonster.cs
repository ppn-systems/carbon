// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Application.World.Combat.Kills;

/// <summary>A killed monster as its loot is rolled.</summary>
/// <param name="LootTableId">Its table; <see langword="null"/> when it drops none.</param>
/// <param name="Level">Its level.</param>
/// <param name="NetworkId">Its network id, which the roll is keyed by.</param>
/// <param name="Position">Where its body lies.</param>
internal readonly record struct FallenMonster(string? LootTableId, ushort Level, ulong NetworkId, Vector2 Position);
