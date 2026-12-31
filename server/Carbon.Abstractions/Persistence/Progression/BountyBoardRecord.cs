// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Bounties;

namespace Carbon.Abstractions.Persistence.Progression;

/// <summary>One character's board, to be saved.</summary>
public sealed record BountyBoardRecord(Guid CharacterId, BountyBoardState Board);
