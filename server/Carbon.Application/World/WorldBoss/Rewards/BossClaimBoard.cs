// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading;

namespace Carbon.Application.World.WorldBoss.Rewards;

/// <summary>
/// The unpaid world boss claims, shared by every world: each pays the players it holds. A claim is removed under
/// <see cref="Gate"/>, which is released before it is paid, so it is paid once. A world takes this lock inside its own.
/// </summary>
internal sealed class BossClaimBoard
{
    public Lock Gate { get; } = new();

    public List<BossClaim> Claims { get; } = new(64);
}
