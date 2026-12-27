// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Scaling;

namespace Carbon.BalanceSim;

/// <summary>One kill the hours above the run count on.</summary>
/// <param name="Monster">Stats of the monster.</param>
/// <param name="Rank">Its rank.</param>
/// <param name="IsNight">Whether it is fought at night.</param>
/// <param name="Chance">Chance of meeting it, among the kills of its time of day.</param>
/// <param name="Power">Power (SM) the kill pays.</param>
/// <param name="Seconds">Play time from one such kill to the next.</param>
internal sealed record EndgameKill(ScaledMonsterStats Monster, MonsterRank Rank, bool IsNight, double Chance, ulong Power, double Seconds);
