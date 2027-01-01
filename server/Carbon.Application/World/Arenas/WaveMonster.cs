// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;

namespace Carbon.Application.World.Arenas;

/// <summary>A monster as a wave names it.</summary>
/// <param name="MonsterId">Its id in the catalog.</param>
/// <param name="Level">The level it fights at.</param>
/// <param name="Rank">Its rank.</param>
internal readonly record struct WaveMonster(string MonsterId, int Level, MonsterRank Rank);
