// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence.Progression;

namespace Carbon.Application.World.Bounties;

/// <summary>A board that paid its hero, as taken for a world save, and how many claims it had paid by then.</summary>
internal readonly record struct PaidBoard(BountyBoardRecord Row, int Claims);
