// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.BalanceSim;

/// <summary>One monster of the spawn tables as the estimate meets it: a normal one by day, an elite one by night.</summary>
/// <param name="Day">The day kill.</param>
/// <param name="Night">The night kill.</param>
internal sealed record EndgameEncounter(EndgameKill Day, EndgameKill Night);
