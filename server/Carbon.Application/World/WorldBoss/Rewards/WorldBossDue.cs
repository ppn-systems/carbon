// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.WorldBoss.Rewards;

/// <summary>A claim taken off the board to be paid: who, what, and the price it is rolled with.</summary>
internal readonly record struct WorldBossDue(PlayerState State, BossClaim Claim, int Stage, double Budget);
